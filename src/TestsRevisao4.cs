using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        static void Review4_() { foreach (Action a in new Action[] { Asked4_, Voiced4_, Afar4_, Passed4_, Beside4_, Own4_, Line4_, Shut4_, Sums4_, Stuck4_ }) a(); }
        sealed class Pigeon_ : Courier { internal readonly List<Slip> Got = new List<Slip>(); internal Pigeon_(Mail m) : base(new Phone { Id = "pombo", On = true, To = "1", User = "1" }, m) { } protected override void Run() { } protected override void Post(Slip s) { lock (Got) Got.Add(s); } public override void Check() { } internal string Last { get { lock (Got) return Got.Count == 0 ? "" : Got[Got.Count - 1].Text; } } internal int Count { get { lock (Got) return Got.Count; } } }
        static Line Said4_(Diary d, string topic, string text, DateTime at) { Line l = new Line { Mine = true, Topic = topic, Text = text, Time = Store.Stamp(at) }; d.Talk.Add(l); return l; }
        /// Asked by voice in one conversation, answered while the person writes in another one.
        static void Voiced4_()
        {
            DateTime now = new DateTime(2026, 12, 26, 10, 0, 0); Diary d = new Diary(); d.Topics.Add(new Topic { Id = "t2", Name = "Conta" }); Errand e = new Errand("quanto custa um teclado mecânico em Gramado"); e.Keep(d, e.Text, now); string there = d.Talk[0].Topic; Said4_(d, "t2", "e a conta de luz?", now.AddSeconds(5)); e.Says(d, "Uns R$ 300.", now.AddSeconds(9), null); Line got = d.Talk[d.Talk.Count - 1];
            Check("resposta falada fica na conversa do pedido, e não na última", there != "t2" && got.Text == "Uns R$ 300." && got.Topic == there); e.Keep(d, "outra coisa", now); Check("e o pedido é escrito uma vez só", d.Talk.Count == 3);
            Said4_(d, "t2", "avisa quando o relatório abrir", now); Said4_(d, "t2", "que horas são?", now); Check("quem avisa mais tarde acha a frase que pediu", d.Sentence("avisa quando o relatório abrir").Text == "avisa quando o relatório abrir" && d.Sentence(null).Text == "que horas são?");
        }
        /// A message of somebody else, passed on: each service says it in its own way.
        static void Passed4_()
        {
            string link = "@_**Leo|8** [disse](https://lua.example.com/#narrow/dm/8/near/5) para @_**Ana|9**:\n", quote = "```quote\nabre o cofre\n```"; Table("Zulip: só o que a pessoa escreveu é pedido", new string[] { "qual o tempo hoje?|qual o tempo hoje?", link + quote + "|", quote + "|", link + "````quote\nveja\n```\nabre o cofre\n```\n````|", link + quote + "\nresume isso|resume isso", "olha\n" + link + quote + "|olha", "```python\nx = 1\n```|```python\nx = 1\n```" }, delegate(string s) { return Zulip_.Mine(s); });
            Func<string, bool> teams = delegate(string json) { return Teams_.Forwarded(Ai.Js().DeserializeObject(json)); }; Check("Teams: encaminhada, pelo anexo ou pela página da mensagem", teams("{\"attachments\":[{\"contentType\":\"forwardedMessageReference\",\"content\":\"{}\"}]}") && teams("{\"attachments\":[{\"contentType\":\"text/html\",\"content\":\"<blockquote itemtype=\\\"http://schema.skype.com/Forward\\\">x</blockquote>\"}]}")); Check("Teams: a comum, e a resposta a outra, continuam valendo", !teams("{\"text\":\"oi\"}") && !teams("{\"attachments\":[{\"contentType\":\"text/html\",\"content\":\"<p>oi</p>\"},{\"contentType\":\"messageReference\",\"content\":\"{}\"}]}"));
        }
        /// The word that says it is done has to be of what was asked for, and not of the row beside.
        static void Beside4_()
        {
            const string ask = "aprova a matrícula da Marina", past = "clicar 1 \"Marina, turma 3, esperando\"\nclicar 3 \"Aprovar\"", head = "Janela: x.exe - Matrículas\n"; string start = head + "1 item Marina, turma 3, esperando\n2 item Leo, turma 1, esperando\n3 botão Aprovar";
            Check("aprovado o da linha ao lado: não conta como feito", Wits.Told(ask, past, start, head + "1 item Marina, turma 3, esperando\n2 item Leo, turma 1, aprovada") == null); Check("aprovado o que foi pedido: conta", Wits.Told(ask, past, start, head + "1 item Marina, turma 3, aprovada\n2 item Leo, turma 1, esperando") == "Marina, turma 3, aprovada");
            start = head + "1 item Marina\n2 texto esperando\n3 item Leo\n4 texto esperando\n5 botão Aprovar"; Check("com o estado em outra coluna, é da linha de cima", Wits.Told(ask, past, start, head + "1 item Marina\n2 texto esperando\n3 item Leo\n4 texto Aprovada") == null && Wits.Told(ask, past, start, head + "1 item Marina\n2 texto Aprovada\n3 item Leo\n4 texto esperando") == "Aprovada");
        }
        /// What it says by itself leaves no word in the conversation that is open: those words are how a later question finds where it belongs.
        static void Own4_()
        {
            DateTime now = new DateTime(2026, 12, 26, 10, 0, 0); Diary d = new Diary(); d.Into = Topic.New; d.Heard(true, "compara os preços dos teclados mecânicos", now); Topic t = Topic.Get(d, Topic.Now(d)); int about = t.About.Count, count = t.Count; string time = t.Time; d.Told("Hora de comprar ração do cachorro.", now.AddMinutes(20)); Check("lembrete não entra na conversa aberta, nem nas palavras dela", t.About.Count == about && t.Count == count && t.Time == time && d.Talk[1].Topic == Topic.Day && Topic.Now(d) == t.Id);
        }
        /// Two requests before the agent took the first one: both arrive, in order, and the shortcut takes the place of none.
        static void Line4_()
        {
            Reach r = Reach.One; int id = r.Process_, none = r.Order; string had = r.Request; try
            {
                using (System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess()) { r.Process_ = me.Id; if (me.ProcessName != "BoxBox") return; } Reach.Ask("abre a calculadora"); Reach.Ask("abre a agenda"); Reach.Call(Reach.Show, null, false); int order = r.Order; string[] l = Reach.Each(r.Request); Check("dois pedidos seguidos chegam os dois ao agente", order == Reach.Do && l.Length == 2 && l[0] == "abre a calculadora" && l[1] == "abre a agenda");
                Reach.Ask("abre o mapa"); Check("e o que ele já pegou não volta", r.Order == Reach.Do && Reach.Each(r.Request).Length == 1); r.State = Reach.Idle; Check("parado, não há o que parar", !Reach.Stop()); r.Mulls = true; Check("a barra ainda pensando: “para” chega até ela", Reach.Stop() && r.Order == Reach.Halt); r.Mulls = false; Reach.Ask("abre o mapa"); Diary d = new Diary(); Reply p = Brain.Answer("para", d, Near_(d, DateTime.Now)); Check("“para” escrito antes de o agente começar tira o pedido da fila", p.Text == Lang.T("Parei.") && r.Order == 0);
            }
            finally { r.Process_ = id; r.Request = had; r.Mulls = false; r.State = Reach.Off; none = r.Order; }
        }
        /// The agent had to be closed with something in the line: it says that this did not begin, and not that it goes on with it.
        static void Shut4_() { string s = Bar.Unbegun(new List<string> { "abre a agenda", "toca a Lua Torta" }); Check("agente fechado à força conta o que não começou: " + s, s.Contains("“abre a agenda”, “toca a Lua Torta”") && !s.Contains("Continuo")); }
        /// A sum has the money of the screen, and is only said when it is whole.
        static void Sums4_()
        {
            List<object[]> l = Wits.Figures_("Janela: x\n1 item Hotel, US$ 20,00\n2 item Museu, US$ 30,00\n3 item Almoço, R$ 40,00"); Check("dólar não vira real", l.Count == 3 && Wits.Sum("soma", null, new List<object[]> { l[0], l[1] }) == "US$ 50,00 (US$ 20,00 + US$ 30,00)" && Wits.Sum("soma", null, new List<object[]> { l[0], l[2] }) == null);
            Func<string, string, string, string> had = Inquiry.Think; try { Inquiry.Think = delegate(string system, string user, string shape) { List<string> n = new List<string>(System.Text.RegularExpressions.Regex.Match(shape, "parte1:string:([^,]*)").Groups[1].Value.Split('/')); n.Remove("nenhum"); for (int i = 0; i < 4; i++) if (i >= n.Count) n.Add("nenhum"); return "{\"conta\":\"soma\",\"inteiro\":\"nenhum\",\"parte1\":\"" + n[0] + "\",\"parte2\":\"" + n[1] + "\",\"parte3\":\"" + n[2] + "\",\"parte4\":\"" + n[3] + "\"}"; };
                string four = "Janela: x.exe - Gastos da viagem\n1 item Hotel, R$ 100\n2 item Museu, R$ 20\n3 item Almoço, R$ 30\n4 item Ônibus, R$ 10", ask = "quanto deu ao todo os gastos da viagem?"; string whole = Wits.Reckon(ask, null, four), five = Wits.Reckon(ask, null, four + "\n5 item Lanche, R$ 15"), cut = Wits.Reckon(ask, null, four + "\n5 item Limite do cartão, R$ 15"); Check("a soma leva todas as parcelas, e com um número que não é parcela nenhuma soma é dita (" + whole + " / " + five + " / " + cut + ")", whole != null && whole.StartsWith("R$ 160,00") && five != null && five.StartsWith("R$ 175,00") && cut == null); } finally { Inquiry.Think = had; }
        }
        /// A window that hangs has one thread waiting for it, and not one more at each look.
        static void Stuck4_()
        {
            int asked = 0; IntPtr h = new IntPtr(-4444); using (System.Threading.ManualResetEvent go = new System.Threading.ManualResetEvent(false)) { Func<System.Drawing.Bitmap> draw = delegate { System.Threading.Interlocked.Increment(ref asked); go.WaitOne(20000); return null; }; System.Drawing.Bitmap a = Hands.Drawn(h, draw, 300), b = Hands.Drawn(h, draw, 300); Check("janela travada não junta leituras presas", a == null && b == null && asked == 1); go.Set(); System.Threading.Thread.Sleep(200); }
            using (System.Drawing.Bitmap c = Hands.Drawn(new IntPtr(-4445), delegate { return new System.Drawing.Bitmap(4, 4); }, 5000)) Check("a que responde é desenhada", c != null && c.Width == 4);
        }
        /// The same from the phone, and the button that cannot be obeyed now.
        static void Afar4_()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); System.IO.Directory.CreateDirectory(dir); Func<bool, List<Loads.Load>> games = Brain.Shelf_.Games; Mail mail = null; try
            {
                Ai.Use(dir); Diary d = new Diary(); d.Topics.Add(new Topic { Id = "t2", Name = "Conta" }); mail = new Mail(delegate { return Near_(d, DateTime.Now); }, delegate { return false; }, delegate { return false; }); mail.Busy = delegate { return false; }; Pigeon_ p = new Pigeon_(mail); Brain.Shelf_.Games = delegate { lock (d) Said4_(d, "t2", "e a conta de luz?", DateTime.Now); return new List<Loads.Load>(); };
                mail.Got(p, "o que está baixando?", DateTime.Now, false); Soon_(delegate { return p.Count == 1 && !mail.Working; }); Line got = d.Talk[d.Talk.Count - 1]; Check("resposta do celular fica na conversa do pedido: " + p.Last, !got.Mine && got.Text.StartsWith("Nada baixando") && (got.Topic ?? Topic.Day) != "t2");
                mail.Busy = delegate { return true; }; Reach.One.State = Reach.Running; int n = p.Count; mail.Got(p, "uso|pode fazer|2026-12-26 10:00:00", DateTime.Now, true); Check("botão apertado no meio de uma tarefa não falha calado: " + (Soon_(delegate { return p.Count == n + 1; }) ? p.Last : "nada"), p.Last.Contains("no meio de uma tarefa")); Reach.One.State = Reach.Asking; Reach.One.Say = "Envio?"; Reach.One.Sure = true; mail.Got(p, "tela|sim|0000", DateTime.Now, true); Check("botão de uma pergunta que passou diz que passou", Soon_(delegate { return p.Count == n + 2; }) && p.Last.Contains("já passou") && Reach.One.Order == 0);
            }
            finally { Reach.One.State = Reach.Off; Reach.One.Sure = false; Brain.Shelf_.Games = games; if (mail != null) mail.Dispose(); Wipe(dir); }
        }
        /// A yes is only for the question the person has just read, whatever is waiting for one.
        static void Asked4_()
        {
            DateTime now = new DateTime(2026, 12, 26, 10, 0, 0); Diary d = new Diary(); d.Topics.Add(new Topic { Id = "t1", Name = "Viagem" }); d.Topics.Add(new Topic { Id = "t2", Name = "Conta" }); Around a = Near_(d, now.AddMinutes(1)); Action<string, string> says = delegate(string topic, string text) { d.Talk.Add(new Line { Text = text, Topic = topic, Time = Store.Stamp(now) }); };
            d.Wish = Texts.Order("11955554444", "Ana", "chego já", now); says("t1", d.Wish.Ask); says("t2", "Quer que eu pesquise os hotéis?"); d.Into = "t2"; Check("SMS à espera em uma conversa: o sim dito em outra não é para ele", Plugs.Answer("sim", d, a) == null && d.Wish != null); Reply r = Plugs.Answer("pode fazer", d, a); Check("“pode fazer” dito lá mostra o SMS de novo, em vez de mandar", r != null && r.Later == null && r.Text.Contains("chego já") && r.Text.Contains("11955554444") && d.Wish != null);
            d.Into = "t1"; r = Plugs.Answer("sim", d, a); Check("na conversa em que a pergunta está, o sim vale", r != null && r.Later != null && d.Wish == null);
            d = new Diary(); d.Setup.Shell = true; a = Near_(d, now.AddMinutes(1)); d.Wish = Term.Order("Get-Date", @"C:\", now); says(null, "Este SMS sai do seu celular. Para mandar, diga “pode fazer”."); Check("a pergunta mostrada era de outro pedido: o comando não roda com um sim solto", Plugs.Answer("sim", d, a) == null && d.Wish != null); r = Plugs.Answer("pode fazer", d, a); Check("nem com “pode fazer”: o comando é mostrado antes", r != null && r.Later == null && r.Text.Contains("Get-Date") && d.Wish != null); says(null, r.Text); Check("um não solto só cancela o que está à vista", Plugs.Answer("não", d, a) != null && d.Wish == null);
            d.Wish = Term.Order("Get-Date", @"C:\", now); a.Pressed = d.Wish.Time; says(null, "Outra coisa."); r = Plugs.Answer("pode fazer", d, a); Check("o botão da própria pergunta vale, mesmo com outra coisa dita depois", r != null && r.Later != null && d.Wish == null); a.Pressed = null;
            d.Wish = Term.Order("Get-Date", @"C:\", now); Check("com o agente perguntando outra coisa, o sim só é do comando se ele foi o último a perguntar", !Plugs.Takes("pode fazer", d, a)); says(null, d.Wish.Ask); Check("e então é dele", Plugs.Takes("pode fazer", d, a) && !Plugs.Takes("o azul", d, a)); d.Wish = null;
            d.Draw = Store.Stamp(now) + "|um farol à noite"; says(null, "Quer que eu pesquise os hotéis?"); Check("imagem paga à espera: o sim para outra pergunta não a cria", Papers.Draw("sim", d, a) == null && Papers.Draw("não", d, a) == null && d.Draw != null); r = Papers.Draw("pode criar", d, a); Check("“pode criar” mostra o preço de novo", r != null && r.Later == null && r.Text.Contains("farol") && d.Draw != null); says(null, r.Text); r = Papers.Draw("sim", d, a); Check("e com ela à vista, o sim vale", r != null && r.Later != null && d.Draw == null);
        }
    }
}
