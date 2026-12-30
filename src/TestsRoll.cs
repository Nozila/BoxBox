using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// An agent of invention that is only asked for its list.
        sealed class Deckhand
        {
            readonly Tube from = new Tube(), to = new Tube(); readonly List<Dictionary<string, object>> got = new List<Dictionary<string, object>>(); public int Closed; public readonly Muster Muster; public Roll Now { get { return Muster.Copy(); } }
            public Deckhand(int slow) { Thread t = new Thread(delegate() { using (StreamReader r = new StreamReader(to, Encoding.UTF8)) for (string s = r.ReadLine(); s != null; s = r.ReadLine()) lock (got) got.Add(Peer.Parse(s)); }); t.IsBackground = true; t.Start(); Muster = new Muster(new Roll { Id = "r", Agent = "a" }, new Seance { Agent = "a", Over = true }, new Peer(from, to), delegate { Interlocked.Increment(ref Closed); from.Shut(); to.Shut(); }, delegate { return ""; }, delegate(string f) { return f.Contains("proibida") ? "não serve" : null; }, delegate { }, slow); Muster.Go(); }
            public Dictionary<string, object> Next() { Dictionary<string, object> r = null; Soon_(delegate { lock (got) { if (got.Count == 0) return false; r = got[0]; got.RemoveAt(0); return true; } }); return r; } public int Left { get { lock (got) return got.Count; } }
            void Put(object o) { byte[] b = Encoding.UTF8.GetBytes(Ai.Js().Serialize(o) + "\n"); from.Write(b, 0, b.Length); } public void Reply(object to_, object result) { Put(Ai.Map("jsonrpc", "2.0", "id", Ai.Get(to_, "id"), "result", result)); } public void Refuse(object to_, int code, string why) { Put(Ai.Map("jsonrpc", "2.0", "id", Ai.Get(to_, "id"), "error", Ai.Map("code", code, "message", why))); } public void Ask(string method) { Put(Ai.Map("jsonrpc", "2.0", "id", 77, "method", method, "params", Ai.Map())); }
            /// Greets, saying that it knows how to list. Gives back the first question about the list.
            public Dictionary<string, object> Begin() { Reply(Next(), Able_(Ai.Map())); return Next(); } public bool Is(string state) { return Soon_(delegate { return Now.State == state; }); }
        }
        static Dictionary<string, object> Able_(object list) { return Ai.Map("protocolVersion", 1, "agentCapabilities", Ai.Map("loadSession", true, "sessionCapabilities", list == null ? Ai.Map() : Ai.Map("list", list))); }
        static object Kept_(string id, string cwd, string title, string at) { return Ai.Map("sessionId", id, "cwd", cwd, "title", title, "updatedAt", at); }

        /// The conversations that the agent itself keeps: only asked to who says it knows, read page by page, and opened again.
        static void Roll_()
        {
            DateTime now = new DateTime(2026, 12, 29, 15, 0, 0); Func<object, string> read = delegate(object row) { Bygone y = Muster.Read(row, now); return y == null ? "nada" : y.Key + "|" + y.Title + "|" + (y.At == "" ? "sem hora" : "com hora"); };
            foreach (object[] t in new object[][] { new object[] { Kept_("s1", @"C:\a", "Pão", "2026-12-20T10:00:00Z"), "s1|Pão|com hora" }, new object[] { Kept_("s1", @"C:\a", null, null), "s1||sem hora" }, new object[] { Kept_("s1", @"C:\a", "x\u202Ey\nz", "ontem"), "s1|x[202E]y z|sem hora" }, new object[] { Kept_("s1", @"C:\a", "t", "2090-01-01T00:00:00Z"), "s1|t|sem hora" }, new object[] { Kept_("", @"C:\a", "t", null), "nada" }, new object[] { Kept_("s1", null, "t", null), "nada" }, new object[] { Ai.Map("sessionId", 7, "cwd", @"C:\a"), "nada" }, new object[] { Kept_(new string('k', 501), @"C:\a", "t", null), "nada" }, new object[] { "torto", "nada" }, new object[] { null, "nada" } }) { string got = read(t[0]); Check("lista do agente, uma linha: " + t[1], got == (string)t[1]); }
            Bygone when = Muster.Read(Kept_("s", @"C:\a", "", "2026-12-20T10:00:00-03:00"), now); Check("lista do agente: a hora vira a daqui", Store.Time(when.At).ToUniversalTime() == new DateTime(2026, 12, 20, 13, 0, 0));

            Deckhand d; foreach (object list in new object[] { null, false, true, "sim" }) { d = new Deckhand(8000); d.Reply(d.Next(), Able_(list)); Check("lista: quem não anuncia não recebe a pergunta", d.Is("bad") && d.Now.Note.Contains("não oferece") && !d.Muster.Met.Lists && d.Left == 0 && Soon_(delegate { return d.Closed == 1; })); }
            d = new Deckhand(8000); Dictionary<string, object> m = d.Next(); Check("lista: primeiro o cumprimento", (string)Ai.Get(m, "method") == "initialize" && d.Now.State == "read"); d.Reply(m, Able_(Ai.Map())); m = d.Next(); Check("lista: a primeira página vai sem marca", (string)Ai.Get(m, "method") == "session/list" && Ai.Get(Ai.Get(m, "params"), "cursor") == null && d.Muster.Met.Lists);
            d.Ask("fs/read_text_file"); object no = d.Next(); Check("lista: o que ele pede no meio é recusado", Ai.Get(Ai.Get(no, "error"), "code") is int && (int)Ai.Get(Ai.Get(no, "error"), "code") == -32601); d.Reply(m, Ai.Map("sessions", new object[] { Kept_("s1", @"C:\a", "Velha", "2026-12-01T10:00:00Z"), Kept_("s2", @"C:\proibida", "Outra", "2026-12-02T10:00:00Z"), "torto" }, "nextCursor", "p==2/ç")); m = d.Next(); Check("lista: a marca volta como veio", (string)Ai.Get(Ai.Get(m, "params"), "cursor") == "p==2/ç");
            d.Reply(m, Ai.Map("sessions", new object[] { Kept_("s3", @"C:\a", "Nova", "2026-12-20T10:00:00Z"), Kept_("s1", @"C:\a", "Repetida", null) })); Check("lista: junta as páginas, sem repetir, da mais nova para a mais velha", d.Is("done") && string.Join(",", d.Now.All.ConvertAll<string>(delegate(Bygone y) { return y.Key; }).ToArray()) == "s3,s2,s1" && !d.Now.More && d.Now.All[0].Agent == "a"); Check("lista: a pasta que não serve vem com o motivo", d.Now.All[1].Bad == "não serve" && d.Now.All[0].Bad == null); Check("lista: acabou, fecha o programa uma vez só", Soon_(delegate { return d.Closed == 1; }));

            d = new Deckhand(8000); d.Reply(d.Begin(), Ai.Map("sessions", new object[0])); Check("lista: vazia é resposta, não erro", d.Is("done") && d.Now.All.Count == 0 && d.Now.Note == null); d = new Deckhand(8000); d.Reply(d.Begin(), Ai.Map("nextCursor", "a")); Check("lista: sem a lista dentro é falha", d.Is("bad") && d.Now.Note != null);
            d = new Deckhand(8000); d.Refuse(d.Begin(), -32603, "quebrou"); Check("lista: a falha diz o que ele disse", d.Is("bad") && d.Now.Note.Contains("quebrou")); d = new Deckhand(8000); d.Refuse(d.Begin(), -32000, "auth"); Check("lista: pede para entrar na conta no programa dele", d.Is("bad") && d.Now.Note == Helm.Login); d = new Deckhand(1200); d.Begin(); Check("lista: quem se cala é fechado", d.Is("bad") && Soon_(delegate { return d.Closed == 1; }));
            d = new Deckhand(8000); d.Reply(d.Begin(), Ai.Map("sessions", new object[] { Kept_("s1", @"C:\a", "t", null) }, "nextCursor", "x")); d.Refuse(d.Next(), -32602, "cursor"); Check("lista: página seguinte que falha não apaga a primeira", d.Is("done") && d.Now.All.Count == 1 && d.Now.More);
            d = new Deckhand(8000); m = d.Begin(); int asked = 1; while (asked < 30 && d.Now.State == "read") { d.Reply(m, Ai.Map("sessions", new object[] { Kept_("p" + asked, @"C:\a", "t", null) }, "nextCursor", asked < 3 ? "m" + asked : "m2")); if (d.Now.State != "read") break; m = asked == 3 ? null : d.Next(); if (m == null) break; asked++; } Check("lista: marca que se repete não prende em círculo (" + asked + ")", d.Is("done") && asked == 3 && d.Now.All.Count == 3 && d.Now.More);
            d = new Deckhand(8000); m = d.Begin(); object[] many = new object[Muster.Most + 5]; for (int i = 0; i < many.Length; i++) many[i] = Kept_("n" + i, @"C:\a", "t", null); d.Reply(m, Ai.Map("sessions", many)); Check("lista: para em " + Muster.Most + " e diz que há mais", d.Is("done") && d.Now.All.Count == Muster.Most && d.Now.More);

            // an agent that goes on without telling the old messages again
            Oar o = new Oar(8000, Peer.Most); o.Helm.Reopen("s1"); o.Reply(o.Next(), Ai.Map("protocolVersion", 1, "agentCapabilities", Ai.Map("sessionCapabilities", Ai.Map("resume", Ai.Map())))); m = o.Next(); Check("retomar: usa o pedido que ele anunciou", (string)Ai.Get(m, "method") == "session/resume" && (string)Ai.Get(Ai.Get(m, "params"), "sessionId") == "s1"); o.Reply(m, Ai.Map()); Check("retomar: avisa que as antigas não aparecem, e segue", o.Is("done") && o.Now.Note.StartsWith("Retomada") && o.Helm.Send("e agora") == null && (string)Ai.Get(o.Next(), "method") == "session/prompt"); o.Helm.Dispose();
            Asked_();
        }

        /// From the window to the agent and back, through the files both read.
        static void Asked_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Func<Rower, string, Boat> start = Crew.Start; Func<bool> raised = Sessions.Raised; Tube from = null, to = null; int opened = 0; string where = null; try
            {
                Crew.Quit(); Crew.Look_(dir); Sessions.Raised = delegate { return false; }; Crew.Start = delegate(Rower r, string f) { where = f; Tube a = from = new Tube(), b = to = new Tube(); opened++; return new Boat { From = a, To = b, End = delegate { a.Shut(); b.Shut(); }, Last = delegate { return ""; } }; }; Crew.Add(new Rower { Name = "Remo", Path = @"C:\Programas\remo.exe" }); Rower one = Crew.Box.Now.All[0];
                Func<StreamReader, object, object> answer = delegate(StreamReader r, object result) { object q = Peer.Parse(r.ReadLine()); byte[] b = Encoding.UTF8.GetBytes(Ai.Js().Serialize(Ai.Map("jsonrpc", "2.0", "id", Ai.Get(q, "id"), "result", result)) + "\n"); from.Write(b, 0, b.Length); return q; };
                Check("guardadas: conversa que ninguém contou não abre", Crew.Reopen(one.Id, "fora") != null && opened == 0); Crew.Ask(new Bid { Kind = "list", To = one.Id }); Crew.Look(); Check("guardadas: a janela pede, e aparece que está lendo", Soon_(delegate { return Crew.Air.Now.Rolls.Count == 1 && Crew.Air.Now.Rolls[0].State == "read"; }) && opened == 1 && Directory.Exists(where)); Check("guardadas: pedir de novo no meio não abre outro", Crew.Seek(one.Id) == null && opened == 1);
                using (StreamReader r = new StreamReader(to, Encoding.UTF8)) { answer(r, Able_(Ai.Map())); answer(r, Ai.Map("sessions", new object[] { Kept_("fora", dir, "Feita no programa dele", "2026-12-20T10:00:00Z") })); Check("guardadas: chegam na janela, e o que ele sabe fica escrito", Soon_(delegate { Afloat a = Crew.Air.Now; return a.Rolls.Count == 1 && a.Rolls[0].State == "done" && Crew.Theirs(Crew.Box.Now, a, one.Id).Count == 1 && Crew.Box.Now.All[0].Lists == true; })); } Check("guardadas: só olhar não põe nada na lista de cima", Crew.Box.Now.Past.Count == 0);
                Check("guardadas: a de outro agente não serve", Crew.Reopen("outro", "fora") != null && opened == 1); Check("guardadas: reabre a que ele contou", Crew.Reopen(one.Id, "fora") == null && opened == 2 && where == dir); using (StreamReader r = new StreamReader(to, Encoding.UTF8)) { answer(r, Able_(Ai.Map())); object q = answer(r, Ai.Map()); Check("guardadas: com o número e a pasta dela", (string)Ai.Get(q, "method") == "session/load" && (string)Ai.Get(Ai.Get(q, "params"), "sessionId") == "fora" && (string)Ai.Get(Ai.Get(q, "params"), "cwd") == dir); Check("guardadas: passa para a lista de cima e não aparece duas vezes", Soon_(delegate { return Crew.Box.Now.Past.Count == 1 && Crew.Theirs(Crew.Box.Now, Crew.Air.Now, one.Id).Count == 0; })); }
                Check("guardadas: pasta de outro computador não serve, com a barra de qualquer lado", Crew.Bad(@"\\localhost\" + dir.Replace(':', '$')) != null && Crew.Bad("//localhost/" + dir.Replace(':', '$').Replace('\\', '/')) != null && Crew.Bad(dir) == null);
                Crew.Box.Edit(delegate(Roster x) { x.All[0].Lists = false; }); Check("guardadas: quem já disse que não oferece nem é aberto", Crew.Seek(one.Id) != null && opened == 2);
            }
            finally { Crew.Quit(); Crew.Start = start; Thread.Sleep(1300); Crew.Look_(null); Sessions.Raised = raised; Wipe(dir); }
        }
    }
}
