using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace BoxBox
{
    /// One way of answering. Yes: it lets the agent go on with what it asked; what cannot be told apart from a yes counts as one.
    public sealed class Option_ { public string Id { get; set; } public string Name { get; set; } public bool Yes { get; set; } }
    /// A question of an agent, waiting for the person. N: its number, so that a late click never answers the next one. Lines: what it is about, each with a label. Write: it is answered with words.
    public sealed class Query { public int N { get; set; } public string Title { get; set; } public List<string[]> Lines { get; set; } public List<Option_> Options { get; set; } public bool Write { get; set; } public Query() { Lines = new List<string[]>(); Options = new List<Option_>(); } }
    /// A conversation with an agent opened by Box Box, as it is shown. State: the same words of Sessions. Said: "me" or "it", the text and the time. Doing: "pending", "in_progress", "completed" or "failed", and what.
    public sealed class Seance
    {
        public string Id { get; set; } public string Agent { get; set; } public string Name { get; set; } public string Cwd { get; set; } public string Title { get; set; } public string Key { get; set; } public string State { get; set; } public string Note { get; set; } public string At { get; set; } public bool Over { get; set; }
        /// What the agent said of itself in the greeting. Met: it was greeted; Loads: it opens an earlier conversation again; Pictures and Files: it takes them inside a request.
        public bool Met { get; set; } public bool Loads { get; set; } public bool Resumes { get; set; } /* goes on with one without telling it again */ public bool Lists { get; set; } /* says which ones it keeps */ public bool Pictures { get; set; } public bool Files { get; set; }
        public List<string[]> Said { get; set; } public List<string[]> Doing { get; set; } public List<string[]> Plan { get; set; } public Query Query { get; set; }
        public Seance() { Said = new List<string[]>(); Doing = new List<string[]>(); Plan = new List<string[]>(); State = "work"; }
        internal string Folder { get { string c = (Cwd ?? "").TrimEnd('\\', '/'); return c.Substring(c.LastIndexOfAny(new char[] { '\\', '/' }) + 1); } }
    }

    /// Holds one conversation in the Agent Client Protocol, version 1: https://agentclientprotocol.com/protocol/v1/overview.
    /// Box Box offers the agent nothing of its own, neither files nor a terminal: what the agent does, it does by itself, and asks first when its own rules say so. The question goes to the person, and no answer is ever made up here.
    sealed class Helm : IDisposable
    {
        /// A question on its way: what to send back when it is answered.
        sealed class Knock { public object Id; public Query Query; public Dictionary<string, string> Ids; public Form_ Form; }
        /// A form of the agent, asked one field at a time.
        sealed class Form_ { public string Message; public List<Field> Fields = new List<Field>(); public int At; public Dictionary<string, object> Got = new Dictionary<string, object>(); }
        sealed class Field { public string Name, Title, About, Type; public bool Must; public List<string[]> Options = new List<string[]>(); }
        internal const int Slow = 60000, Stopping = 10000, Commands = 6000;
        readonly Peer peer; readonly Action end; readonly Action changed; readonly Func<string> last; readonly object gate = new object(); readonly Seance now; readonly Dictionary<string, Dictionary<string, object>> tools = new Dictionary<string, Dictionary<string, object>>(); readonly List<string> order = new List<string>(); readonly Queue<Knock> knocks = new Queue<Knock>();
        string session, message; bool busy, fresh, closed, stopped, loading; int count; readonly int slow; Timer late;
        /// end: closes the program; last: the last thing it wrote about an error.
        public Helm(Seance s, Stream from, Stream to, Action end, Func<string> last, Action changed) : this(s, new Peer(from, to), end, last, changed, Slow) { }
        internal Helm(Seance s, Peer p, Action end, Func<string> last, Action changed, int slow)
        {
            now = s; peer = p; this.end = end; this.last = last; this.changed = changed; this.slow = slow; s.State = "work"; Beat(); peer.Asked = Asked; peer.Told = Told; peer.Ended = Ended; late = new Timer(delegate { bool open; lock (gate) open = (session == null || loading) && !closed; if (open) Stop_("bad", Lang.T("O agente não respondeu a tempo.") + Last()); }, null, slow, Timeout.Infinite);
        }
        /// Greets, opens a conversation in the folder and sends the first request.
        public void Open(string text) { Open(text, new List<Enclosure>()); }
        public void Open(string text, List<Enclosure> with)
        {
            lock (gate) Say(true, Shown(text, with), null); Greet(delegate
            {
                peer.Ask("session/new", Ai.Map("cwd", now.Cwd, "mcpServers", new object[0]), delegate(object s, object no)
                {
                    if (no != null) { Failed(no); return; } string id = Ai.Get(s, "sessionId") as string; if (string.IsNullOrEmpty(id) || id.Length > 500) { Stop_("bad", Lang.T("O agente não abriu a conversa como o protocolo pede.")); return; } string refused; lock (gate) { if (closed) return; session = id; now.Key = id; refused = Enclosure.Refused(with, now.Pictures, now.Files); if (refused != null) { string[] mine = now.Said[now.Said.Count - 1]; mine[1] = Lang.T("(Não enviado) ") + mine[1]; now.State = "done"; now.Note = refused + Lang.T(" Não mandei nada. Escreva de novo sem o anexo."); Beat(); } } if (refused == null) Prompt(text, with); else changed();
                });
            });
        }
        /// Opens again a conversation that already exists, only if the agent says it knows how. It tells everything that was said, and only then answers.
        public void Reopen(string key)
        {
            lock (gate) now.Note = Lang.T("Abrindo a conversa anterior…"); Greet(delegate
            {
                bool can, whole; lock (gate) { whole = now.Loads; can = whole || now.Resumes; if (can && !closed) { loading = true; session = key; now.Key = key; late.Change(slow, Timeout.Infinite); } } if (!can) { Stop_("bad", Lang.T("Este agente não sabe reabrir conversas anteriores. Comece uma nova.")); return; }
                peer.Ask(whole ? "session/load" : "session/resume", Ai.Map("sessionId", key, "cwd", now.Cwd, "mcpServers", new object[0]), delegate(object s, object no)
                {
                    if (no != null) { Failed(no); return; } lock (gate) { if (closed) return; loading = false; now.State = "done"; now.Note = !whole ? Lang.T("Retomada. Ele não mostra aqui as mensagens antigas, mas diz que lembra delas.") : now.Said.Count == 0 ? Lang.T("Reaberta, mas ele não mandou as mensagens antigas.") : null; now.Doing.Clear(); tools.Clear(); order.Clear(); fresh = true; Beat(); } changed();
                });
            });
        }
        static string Shown(string text, List<Enclosure> with) { foreach (Enclosure e in with) text += "\n" + e.Says; return text; }
        /// How Box Box presents itself: it lends neither files nor a terminal.
        internal static Dictionary<string, object> Hello { get { return Ai.Map("protocolVersion", 1, "clientCapabilities", Ai.Map("fs", Ai.Map("readTextFile", false, "writeTextFile", false), "terminal", false, "elicitation", Ai.Map("form", Ai.Map())), "clientInfo", Ai.Map("name", "box-box", "title", "Box Box", "version", "4")); } }
        /// Writes down what the agent said of itself. Not null: why it cannot be talked to.
        internal static string Learn(Seance s, object r)
        {
            object v = Ai.Get(r, "protocolVersion"); if (!(v is int) || (int)v != 1) return Lang.T("Esse programa fala outra versão do protocolo, que o Box Box ainda não conhece."); object able = Ai.Get(r, "agentCapabilities"), takes = Ai.Get(able, "promptCapabilities"), more = Ai.Get(able, "sessionCapabilities");
            s.Met = true; s.Loads = Ai.Yes(able, "loadSession"); s.Resumes = Ai.Get(more, "resume") is Dictionary<string, object>; s.Lists = Ai.Get(more, "list") is Dictionary<string, object>; s.Pictures = Ai.Yes(takes, "image"); s.Files = Ai.Yes(takes, "embeddedContext"); return null;
        }
        internal static string Login { get { return Lang.T("Ele pede que você entre na conta. Faça isso no próprio programa e comece de novo aqui: o Box Box não lê nem guarda essa conta."); } }
        void Greet(Action then)
        {
            peer.Start(); peer.Ask("initialize", Hello, delegate(object r, object bad)
            {
                if (bad != null) { Failed(bad); return; } string odd; lock (gate) { if (closed) return; odd = Learn(now, r); } if (odd != null) { Stop_("bad", odd); return; } then();
            }); changed();
        }
        void Prompt(string text, List<Enclosure> with)
        {
            List<object> blocks = new List<object>(); blocks.Add(Ai.Map("type", "text", "text", text)); foreach (Enclosure e in with) blocks.Add(e.Block());
            lock (gate) { if (closed || busy) return; busy = true; stopped = false; fresh = true; now.State = "work"; now.Note = null; now.Doing.Clear(); tools.Clear(); order.Clear(); Beat(); }
            peer.Ask("session/prompt", Ai.Map("sessionId", session, "prompt", blocks.ToArray()), delegate(object r, object bad)
            {
                lock (gate) { busy = false; Clear(); } if (bad != null) { Failed(bad); return; } string why = Ai.Get(r, "stopReason") as string; lock (gate) { if (closed) return; now.State = why == "end_turn" || why == "cancelled" || why == "max_tokens" || why == "max_turn_requests" ? "done" : "bad"; now.Note = why == "end_turn" ? null : why == "cancelled" ? Lang.T("Parado por você.") : why == "max_tokens" || why == "max_turn_requests" ? Lang.T("Ele parou no limite dele. Peça para continuar.") : why == "refusal" ? Lang.T("Ele se recusou a continuar.") : Lang.T("Ele parou sem dizer por quê."); foreach (string[] d in now.Doing) if (d[0] == "pending" || d[0] == "in_progress") d[0] = "failed"; Beat(); } changed();
            }); changed();
        }
        /// Another message in the same conversation. null when it went.
        public string Send(string text) { return Send(text, new List<Enclosure>()); }
        public string Send(string text, List<Enclosure> with) { text = (text ?? "").Trim(); if (text == "" || text.Length > 20000) return Lang.T("A mensagem precisa ter entre 1 e 20.000 letras."); lock (gate) { if (closed) return Lang.T("Esta conversa já foi fechada."); if (busy || loading || session == null) return Lang.T("Só dá para escrever quando a resposta termina."); string refused = Enclosure.Refused(with, now.Pictures, now.Files); if (refused != null) return refused; Say(true, Shown(text, with), null); } Prompt(text, with); return null; }
        /// Asks it to stop. Whoever does not stop in ten seconds is closed.
        public void Stop()
        {
            lock (gate) { if (closed || stopped) return; stopped = true; if (session != null && busy) { peer.Tell("session/cancel", Ai.Map("sessionId", session)); Clear(); now.State = "work"; now.Note = Lang.T("Parando…"); if (late != null) late.Dispose(); late = new Timer(delegate { bool still; lock (gate) still = busy && stopped && !closed; if (still) Stop_("done", Lang.T("Não parou quando pedi, então fechei o programa.")); }, null, Stopping, Timeout.Infinite); changed(); return; } } Stop_("done", Lang.T("Parado por você."));
        }
        internal Seance Copy() { lock (gate) return Ai.Js().Deserialize<Seance>(Ai.Js().Serialize(now)); }
        internal bool Closed { get { lock (gate) return closed; } }
        public void Dispose() { Stop_("done", null); }

        // ---- the end of it
        string Last() { string s = last == null ? null : last(); return string.IsNullOrEmpty(s) ? "" : Lang.T(" Ele disse: ") + Peer.Row(Sessions.Mask(s), 220); }
        void Failed(object bad) { object code = Ai.Get(bad, "code"); if (bad == Peer.Gone) return; /* the end of the program says it */ string why = Peer.Row(Sessions.Mask(Ai.Get(bad, "message") as string ?? ""), 300); if (code is int && (int)code == -32000) { Stop_("bad", Login); return; } bool open, old; lock (gate) { old = loading; open = session != null && !old; } if (!open) { Stop_("bad", (old ? Lang.T("Ele não reabriu a conversa: ") : Lang.T("Ele não abriu a conversa: ")) + (why == "" ? Lang.T("sem explicação") : why)); return; } lock (gate) { now.State = "bad"; now.Note = Lang.T("Ele parou com um erro: ") + (why == "" ? Lang.T("sem explicação") : why); Beat(); } changed(); }
        void Ended(string why) { Stop_("bad", why == "big" ? Lang.T("Ele mandou uma mensagem grande demais, então fechei a conversa.") : why == "odd" ? Lang.T("O que ele escreve não segue o protocolo ACP. Confira o comando.") : why == "slow" ? Lang.T("Ele parou de ler o que mando, então fechei a conversa.") : Lang.T("O programa fechou sozinho.") + Last()); }
        void Stop_(string state, string note) { lock (gate) { if (closed) return; closed = true; busy = false; Clear(); now.State = state; if (note != null) now.Note = note; now.Over = true; Beat(); if (late != null) late.Dispose(); late = null; } peer.Dispose(); end(); changed(); }
        /// What was being asked is answered with "cancelled", which is what the protocol wants when the work stops. It is not a yes nor a no.
        void Clear() { while (knocks.Count > 0) { Knock k = knocks.Dequeue(); if (k.Form != null) peer.Answer(k.Id, Ai.Map("action", "cancel")); else peer.Answer(k.Id, Cancelled); } now.Query = null; }
        static Dictionary<string, object> Cancelled { get { return Ai.Map("outcome", Ai.Map("outcome", "cancelled")); } }
        void Beat() { now.At = Store.Stamp(DateTime.Now); }

        // ---- what it tells
        static string Str(object o, string name) { return Ai.Get(o, name) as string; }
        static string Talked(string s) { return Regex.Replace(s ?? "", @"[\u0000-\u0008\u000b-\u001f\u007f-\u009f\u200e\u200f\u202a-\u202e\u2066-\u2069]", ""); }
        void Say(bool me, string text, string id) { if (now.Said.Count > 200) now.Said.RemoveRange(0, 100); now.Said.Add(new string[] { me ? "me" : "it", text.Length > 20000 ? text.Substring(0, 20000) + "…" : text, loading ? "" : Store.Stamp(DateTime.Now) }); /* nobody says when the old ones were */ message = id; fresh = me; }
        void Told(string method, object p)
        {
            if (method != "session/update") return; object u = Ai.Get(p, "update"); string kind = Str(u, "sessionUpdate"); lock (gate)
            {
                if (closed || session == null || Str(p, "sessionId") != session) return; if (loading && late != null) late.Change(slow, Timeout.Infinite); /* a long one takes its time, as long as it keeps coming */ switch (kind)
                {
                    case "user_message_chunk": { if (!loading) return; /* what was just written here is already shown */ string t = Mine(Ai.Get(u, "content")), id = Str(u, "messageId"); if (t == "") return; string[] on = now.Said.Count == 0 ? null : now.Said[now.Said.Count - 1]; if (on == null || on[0] != "me" || id != message) Say(true, t.TrimStart(), id); else if (on[1].Length < 20000) { on[1] += t; if (on[1].Length > 20000) on[1] = on[1].Substring(0, 20000) + "…"; } break; }
                    case "agent_message_chunk": { object c = Ai.Get(u, "content"); string t = Talked(Str(c, "type") == "text" ? Str(c, "text") : ""), id = Str(u, "messageId"); if (t == "") return; string[] on = now.Said.Count == 0 ? null : now.Said[now.Said.Count - 1]; if (fresh || on == null || on[0] != "it" || id != message) Say(false, t.TrimStart(), id); else if (on[1].Length < 20000) { on[1] += t; if (on[1].Length > 20000) on[1] = on[1].Substring(0, 20000) + "…"; } break; }
                    case "tool_call": case "tool_call_update": Tool(u); fresh = true; break;
                    case "plan": now.Plan.Clear(); foreach (object e in Ai.List(Ai.Get(u, "entries"))) if (now.Plan.Count < 40) now.Plan.Add(new string[] { Status(Str(e, "status")), Peer.Row(Str(e, "content"), 200) }); break;
                    case "session_info_update": { string t = Str(u, "title"); if (!string.IsNullOrEmpty(t)) now.Title = Peer.Row(t, 90); break; }
                    default: return;
                }
                Beat();
            } changed();
        }
        static string Mine(object c) { string kind = Str(c, "type"), name = Peer.Row(Str(c, "name") ?? Uri.UnescapeDataString(Regex.Replace(Str(Ai.Get(c, "resource"), "uri") ?? "", @"^.*[/\\]", "")), 120); return kind == "text" ? Talked(Str(c, "text")) : kind == "image" ? "\n" + Enclosure.Tag(true, null) : kind == "resource" || kind == "resource_link" ? "\n" + Enclosure.Tag(false, name) : ""; }
        static string Status(string s) { return s == "in_progress" || s == "completed" || s == "failed" ? s : "pending"; }
        /// Only the fields that came change; the rest stays as it was.
        Dictionary<string, object> Tool(object u)
        {
            string id = Str(u, "toolCallId"); Dictionary<string, object> from = u as Dictionary<string, object>, d; if (string.IsNullOrEmpty(id) || from == null) return null; if (!tools.TryGetValue(id, out d)) { if (order.Count >= 60) { tools.Remove(order[0]); order.RemoveAt(0); } tools[id] = d = Ai.Map(); order.Add(id); } foreach (KeyValuePair<string, object> x in from) if (x.Value != null) d[x.Key] = x.Value;
            now.Doing.Clear(); foreach (string k in order) { Dictionary<string, object> t = tools[k]; string name = Peer.Row(Str(t, "title"), 160); now.Doing.Add(new string[] { Status(Str(t, "status")), name == "" ? Kind(Str(t, "kind")) : name }); } if (now.Doing.Count > 12) now.Doing.RemoveRange(0, now.Doing.Count - 12); return d;
        }
        internal static string Kind(string k) { switch (k) { case "read": return Lang.T("Ler"); case "edit": return Lang.T("Mudar arquivos"); case "delete": return Lang.T("Apagar"); case "move": return Lang.T("Mover ou mudar o nome"); case "search": return Lang.T("Procurar"); case "execute": return Lang.T("Rodar um comando"); case "think": return Lang.T("Pensar"); case "fetch": return Lang.T("Buscar na internet"); case "switch_mode": return Lang.T("Mudar o jeito de trabalhar"); default: return Lang.T("Usar uma ferramenta"); } }

        // ---- what it asks
        void Asked(object id, string method, object p)
        {
            bool permit = method == "session/request_permission"; if (!permit && method != "elicitation/create") { peer.Refuse(id, -32601, "Method not found"); return; } Knock k = null; lock (gate)
            {
                bool mine = session != null && Str(p, "sessionId") == session; if (mine && (!busy || stopped || closed)) { peer.Answer(id, permit ? Cancelled : Ai.Map("action", "cancel")); return; }
                if (mine && knocks.Count < 20) k = permit ? Permit(id, p) : Form(id, p); if (k == null) peer.Refuse(id, -32602, "Invalid params"); else { knocks.Enqueue(k); if (knocks.Count == 1) Show(); }
            } changed();
        }
        void Show() { if (knocks.Count == 0) { now.Query = null; if (busy) now.State = "work"; } else { now.Query = knocks.Peek().Query; now.Query.N = ++count; now.State = "wait"; } Beat(); }
        Knock Permit(object id, object p)
        {
            Dictionary<string, object> t = Tool(Ai.Get(p, "toolCall")); if (t == null) return null; Query q = new Query(); q.Title = Kind(Str(t, "kind")) + "?"; bool whole = Tell(t, q.Lines); Knock k = new Knock { Id = id, Query = q, Ids = new Dictionary<string, string>() };
            foreach (object o in Ai.List(Ai.Get(p, "options"))) { string oid = Str(o, "optionId"), kind = Str(o, "kind"), name = Peer.Row(Str(o, "name"), 200); if (string.IsNullOrEmpty(oid) || k.Ids.Count >= 12) continue; bool no = kind == "reject_once" || kind == "reject_always", always = kind == "allow_always" || kind == "reject_always"; if (!no && !whole) continue; string label = no ? always ? Lang.T("Recusar sempre") : Lang.T("Recusar") : kind == "allow_once" ? Lang.T("Permitir uma vez") : always ? Lang.T("Permitir sempre") : Lang.T("Permitir"); if (always || kind != "reject_once" && kind != "allow_once") label += name == "" ? "" : ": “" + name + "”"; string n = "o" + k.Ids.Count; k.Ids[n] = oid; q.Options.Add(new Option_ { Id = n, Name = label, Yes = !no }); }
            if (k.Ids.Count == 0 && whole) return null; if (!whole) q.Lines.Add(new string[] { Lang.T("Atenção"), Lang.T("É grande demais para mostrar inteiro, então daqui só dá para recusar ou parar.") }); return k;
        }
        /// What it wants to do, taken from the data of the call and not only from the sentence of the agent. false when a command or a place does not fit whole.
        static bool Tell(Dictionary<string, object> t, List<string[]> to)
        {
            bool whole = true, cut = false; object raw = Ai.Get(t, "rawInput"), cmd = Ai.Get(raw, "command") ?? Ai.Get(raw, "cmd"); string line = cmd as string; if (line == null && Ai.List(cmd).Length > 0) line = string.Join(" ", Array.ConvertAll<object, string>(Ai.List(cmd), delegate(object x) { return Pipe.Quote(Convert.ToString(x, CultureInfo.InvariantCulture)); })); if (line != null) { string shown = Peer.Plain(line, Commands); whole &= line.Length <= Commands && shown.Length <= Commands; to.Add(new string[] { Lang.T("Comando"), shown }); string risk = Term.Risk(line); if (risk != null) to.Add(new string[] { Lang.T("Atenção"), risk }); }
            List<string> places = new List<string>(); foreach (object l in Ai.List(Ai.Get(t, "locations"))) { string f = Str(l, "path"); if (f != null && !places.Contains(f)) places.Add(f); } foreach (object c in Ai.List(Ai.Get(t, "content"))) if (Str(c, "type") == "diff") { string f = Str(c, "path"), text = Str(c, "newText") ?? ""; if (f == null) continue; if (!places.Contains(f)) places.Add(f); to.Add(new string[] { Str(c, "oldText") == null ? Lang.T("Texto novo") : Lang.T("Como fica"), Peer.Plain(text, 1200) }); cut |= text.Length > 1200; }
            if (places.Count > 20) whole = false; for (int i = 0; i < places.Count && i < 20; i++) { whole &= places[i].Length <= 1000; to.Insert(i, new string[] { Lang.T("Lugar"), Peer.Plain(places[i], 1000) }); }
            Dictionary<string, object> more = raw as Dictionary<string, object>; if (more != null) { Dictionary<string, object> rest = new Dictionary<string, object>(more); rest.Remove("command"); rest.Remove("cmd"); if (rest.Count > 0) { string all = Ai.Js().Serialize(rest); cut |= all.Length > 1500; to.Add(new string[] { Lang.T("Dados"), Peer.Plain(all, 1500) }); } } else if (raw != null) to.Add(new string[] { Lang.T("Dados"), Peer.Plain(Convert.ToString(raw, CultureInfo.InvariantCulture), 1500) });
            if (cut) to.Add(new string[] { Lang.T("Atenção"), Lang.T("É comprido, e aqui aparece só o começo.") }); if (to.Count == 0) to.Add(new string[] { Lang.T("Atenção"), Lang.T("Ele não disse exatamente o que vai fazer.") }); string title = Peer.Row(Str(t, "title"), 400); if (title != "") to.Add(new string[] { Lang.T("Nas palavras dele"), title }); return whole;
        }
        /// A form: flat, of simple fields. One that asks for a password or a key is not shown: the protocol does not allow it, and nobody should type one there.
        Knock Form(object id, object p)
        {
            Dictionary<string, object> shape = Ai.Get(p, "requestedSchema") as Dictionary<string, object>, all = Ai.Get(shape, "properties") as Dictionary<string, object>; if (Str(p, "mode") != "form" || all == null || all.Count == 0 || all.Count > 12) return null; Form_ f = new Form_(); f.Message = Peer.Plain(Str(p, "message"), 2000); List<string> must = Ai.Strs(shape, "required");
            foreach (KeyValuePair<string, object> x in all)
            {
                Field d = new Field(); d.Name = x.Key; d.Title = Peer.Row(Str(x.Value, "title") ?? x.Key, 120); d.About = Peer.Row(Str(x.Value, "description"), 400); d.Type = Str(x.Value, "type"); d.Must = must.Contains(x.Key); foreach (object e in Ai.List(Ai.Get(x.Value, "enum"))) if (e is string) d.Options.Add(new string[] { (string)e, Peer.Row((string)e, 160) }); foreach (object e in Ai.List(Ai.Get(x.Value, "oneOf"))) if (Str(e, "const") != null) d.Options.Add(new string[] { Str(e, "const"), Peer.Row(Str(e, "title") ?? Str(e, "const"), 160) });
                if (Secret.IsMatch(Talk.Plain(d.Name + " " + d.Title + " " + d.About))) { now.Note = Lang.T("Ele pediu uma senha ou chave por aqui, e isso eu não mostro."); return null; } if (d.Type != "string" && d.Type != "boolean" && d.Type != "number" && d.Type != "integer" || d.Options.Count > 30) { if (d.Must) return null; continue; } f.Fields.Add(d);
            }
            if (f.Fields.Count == 0) return null; Knock k = new Knock { Id = id, Form = f }; Step(k); return k;
        }
        static readonly Regex Secret = new Regex(@"\b(?:senha|password|passwd|passphrase|passcode|pin|token|secret|segredo|api ?_?key|chave|private ?_?key|cvv|cartao|credit ?card|codigo de (?:verificacao|recuperacao)|recovery code)\b|_(?:key|token|secret)\b", RegexOptions.IgnoreCase);
        /// The question of the field where it is; after the last one, everything together to be looked at before it goes.
        void Step(Knock k)
        {
            Form_ f = k.Form; Query q = new Query(); if (f.At >= f.Fields.Count) { q.Title = Lang.T("Mandar estas respostas?"); foreach (Field d in f.Fields) if (f.Got.ContainsKey(d.Name)) { object v = f.Got[d.Name]; string[] named = d.Options.Find(delegate(string[] o) { return o[0] == v as string; }); q.Lines.Add(new string[] { d.Title, named != null ? named[1] : v is bool ? (bool)v ? Lang.T("Sim") : Lang.T("Não") : Convert.ToString(v, Lang.Culture) }); } q.Options.Add(new Option_ { Id = "send", Name = Lang.T("Mandar"), Yes = true }); q.Options.Add(new Option_ { Id = "again", Name = Lang.T("Refazer") }); }
            else { Field d = f.Fields[f.At]; q.Title = d.Title; if (f.Message != "") q.Lines.Add(new string[] { Lang.T("Pergunta"), f.Message }); if (d.About != "") q.Lines.Add(new string[] { Lang.T("Sobre"), d.About }); if (d.Type == "boolean") { q.Options.Add(new Option_ { Id = "yes", Name = Lang.T("Sim"), Yes = true }); q.Options.Add(new Option_ { Id = "no", Name = Lang.T("Não") }); } else if (d.Options.Count > 0) for (int i = 0; i < d.Options.Count; i++) q.Options.Add(new Option_ { Id = "o" + i, Name = d.Options[i][1], Yes = true }); else q.Write = true; if (!d.Must) q.Options.Add(new Option_ { Id = "skip", Name = Lang.T("Pular") }); }
            q.Options.Add(new Option_ { Id = "decline", Name = Lang.T("Não responder") }); k.Query = q;
        }
        /// The answer of the person to question n. far: it comes from a phone that may not touch this computer, so it can only refuse. null when it was taken.
        public string Pick(int n, string option, string words, bool far)
        {
            lock (gate)
            {
                if (closed || knocks.Count == 0 || now.Query == null || now.Query.N != n) return Lang.T("Essa pergunta já passou."); Knock k = knocks.Peek(); Option_ c = option == null ? null : k.Query.Options.Find(delegate(Option_ x) { return x.Id == option; }); if (c == null && (option != null || !k.Query.Write || string.IsNullOrEmpty((words ?? "").Trim()))) return Lang.T("Essa resposta não serve para a pergunta."); if (far && k.Form == null && c.Yes) return Lang.T("Permitir a pedido do celular está desligado. É a mesma chave de mexer na tela, em Ajustes, Conexões.");
                if (k.Form == null) peer.Answer(k.Id, Ai.Map("outcome", Ai.Map("outcome", "selected", "optionId", k.Ids[c.Id])));
                else
                {
                    Form_ f = k.Form; string o = c == null ? null : c.Id; if (o == "decline") peer.Answer(k.Id, Ai.Map("action", "decline")); else if (o == "send") peer.Answer(k.Id, Ai.Map("action", "accept", "content", f.Got));
                    else
                    {
                        if (o == "again") { f.At = 0; f.Got.Clear(); } else { Field d = f.Fields[f.At]; if (o == null) { double v; string w = words.Trim(); if (w.Length > 4000) return Lang.T("Essa resposta é longa demais."); if (d.Type == "string") f.Got[d.Name] = w; else if (!double.TryParse(w.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || d.Type == "integer" && (v != Math.Floor(v) || Math.Abs(v) > 9e15) || double.IsInfinity(v) || double.IsNaN(v)) return Lang.T("Aqui vai um número."); else if (d.Type == "integer") f.Got[d.Name] = (long)v; else f.Got[d.Name] = v; } else if (o == "yes" || o == "no") f.Got[d.Name] = o == "yes"; else if (o != "skip") f.Got[d.Name] = d.Options[int.Parse(o.Substring(1))][0]; f.At++; }
                        Step(k); Show(); changed(); return null;
                    }
                }
                knocks.Dequeue(); Show();
            } changed(); return null;
        }
    }
}
