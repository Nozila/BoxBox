using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        /// The driver of the card changed: the other library of NVIDIA, the one of the profiles and of the curve, is not asked anything either.
        static void OldLib_()
        {
            Func<string> ask = CardLib.Ask; try
            {
                CardLib.Forget(); CardLib.Ask = delegate { return "2"; }; CardLib.Seen("1"); CardLib.Seen("2"); int code; List<VoltPoint> curve = new VoltCurve().Read(out code);
                Check("driver trocado: os perfis dos jogos não chamam mais a biblioteca velha", DriverProfile.WriteAll("lua.exe", new Dictionary<uint, uint?> { { DriverProfile.Limit, 60 } }, false) == CardLib.Old && DriverProfile.Read("lua.exe") == null && DriverProfile.Allowed(DriverProfile.Sync) == null);
                Check("nem a curva, nem o nome do jogo", curve == null && code == CardLib.Old && NvCatalog.Name(@"X:\jogos\lua torta revisao.exe") == null); Check("e a pessoa lê o motivo", VoltCurve.Why(code).Contains("trocado"));
            }
            finally { CardLib.Ask = ask; CardLib.Forget(); }
        }
        /// It opens again by itself only when that takes nothing away from the person.
        static void Calmly_()
        {
            Check("driver trocado: reabre só com tudo parado", CardLib.Free(false, false, false, false, 61) && !CardLib.Free(true, false, false, false, 61) && !CardLib.Free(false, true, false, false, 61) && !CardLib.Free(false, false, true, false, 61) && !CardLib.Free(false, false, false, true, 61) && !CardLib.Free(false, false, false, false, 5));
            bool before = Chore.Busy; Chore.Take("meta revisao"); bool goal = Chore.Busy; Chore.Take("revisao"); bool task = Chore.Busy; Chore.Free("revisao"); Chore.Free("meta revisao"); Check("tarefa no meio segura a reabertura, e meta que continua depois não segura", !before && !goal && task && !Chore.Busy);
        }
        /// A task for one time only that is over says so, instead of an hour that has passed.
        static void Over_()
        {
            DateTime now = new DateTime(2026, 12, 26, 18, 0, 0); Diary d = new Diary(); Func<Action<Chore>, string> say = delegate(Action<Chore> a) { Chore c = new Chore { Id = "x", Text = "Abre o YouTube", Once = "2026-12-26 08:00:00", Next = "2026-12-26 08:00:00", On = false }; a(c); return c.State(now); };
            string done = say(delegate(Chore c) { c.Last = "2026-12-26 08:00:00"; }); Check("tarefa de uma vez só, já feita: " + done, done == "Feita, hoje às 8:00"); Check("perdida, falhada, parada e no meio", say(delegate(Chore c) { c.Missed = c.Once; }) == "Não fiz" && say(delegate(Chore c) { c.Fails = 1; c.Last = c.Once; }) == "Falhou" && say(delegate(Chore c) { }) == "Parada" && say(delegate(Chore c) { c.Began = c.Once; }) == "Fazendo agora");
            Check("a que ainda vai rodar diz quando", say(delegate(Chore c) { c.On = true; c.Next = c.Once = "2026-12-27 08:00:00"; }) == "amanhã às 8:00"); Check("a que espera algo acontecer não inventa uma data", !new Chore { Text = "x", Eye = "app|discord|open", Then = "y" }.State(now).Contains("0001"));
            d.Chores.Add(new Chore { Id = "y", Text = "Abre o YouTube", Once = "2026-12-26 08:00:00", Next = "2026-12-26 08:00:00", Last = "2026-12-26 08:00:00", On = false }); Reply r = Chore.Answer("minhas tarefas", " minhas tarefas ", d, At(now)); Check("e a lista na conversa não a chama de pausada", r != null && r.Text.Contains("feita, hoje às 8:00"));
        }
        /// Held by a game, and then the computer was turned off: the next day it is written down as missed, and not done by surprise.
        static void Held_()
        {
            DateTime t = new DateTime(2026, 12, 26, 8, 0, 1); Diary d = new Diary(); Chore.Later_("amanhã às 8h abre o YouTube", d, At(t.AddHours(-14))); List<Chore> l = Chore.Due(d, t); if (l.Count == 1) { l[0].Run(Near_(d, t), true); l[0].Settle(d); } bool held = l.Count == 1 && d.Chores[0].On && d.Chores[0].Wait > 0;
            l = Chore.Due(d, t.AddHours(20)); Check("adiada por um jogo e o computador desligado: não roda horas depois", held && l.Count == 0 && d.Chores[0].Missed != null && !d.Chores[0].On && d.Chores[0].Wait == 0);
        }
        /// The e-mail was shown, the talk went on to something else, and the yes was for that.
        static void Yes_()
        {
            DateTime now = new DateTime(2026, 12, 26, 10, 0, 0); Diary d = new Diary(); d.Wish = Outbox.Order("ana@exemplo.com", "Ana", null, "Chego às oito. Me espera.", null, now); Around a = Near_(d, now.AddMinutes(3)); d.Heard(false, Outbox.Tell(d.Wish, false), now); d.Heard(false, "Quer que eu abra o bloco de notas?", now.AddMinutes(2));
            Reply r = Plugs.Answer("pode fazer", d, a); Check("o sim para outra pergunta não manda o e-mail: ele é mostrado de novo", r != null && r.Later == null && r.Text.Contains("Me espera.") && r.Text.Contains("ana@exemplo.com") && d.Wish != null); if (r == null) return;
            d.Heard(false, r.Text, now.AddMinutes(3)); r = Plugs.Answer("pode fazer", d, a); Check("e com ele à vista, o sim vale", r != null && r.Later != null && d.Wish == null);
        }
        /// The disk refused the new e-mail, and the one from before is still waiting: the person is not shown one and made to send the other.
        static void Unkept_()
        {
            DateTime now = new DateTime(2026, 12, 26, 10, 0, 0); Diary d = new Diary(); d.Wish = Outbox.Order("leo@exemplo.com", "Leo", null, "Texto velho.", null, now.AddMinutes(-2)); Around a = Near_(d, now); a.Edit = delegate { a.Unsaved = true; }; string[] one = { "41", "From: Ana Torta <ana@exemplo.com>\r\nSubject: Sexta\r\nMessage-ID: <m1@exemplo.com>\r\n\r\n", "Vamos?" }; try
            {
                Letters.Fake = delegate { return new Postman_(Posted(one)); }; Reply r = Outbox.Answer("responde o e-mail da Ana: topo", d, a); string say = r == null || r.Later == null ? "nada" : r.Later(); Check("pedido que o disco não guardou não é mostrado como pronto para sair: " + say, say.StartsWith("Não consegui guardar") && !say.Contains("pode fazer"));
                Wish w = Outbox.Order("ana@exemplo.com", "Ana", null, "Novo.", null, now); a = Near_(d, now); bool old = Outbox.Kept(w, a); d.Wish = w; Check("só vale quando o guardado é o mostrado", !old && Outbox.Kept(w, a));
            }
            finally { Letters.Fake = null; }
        }
        /// "Nothing was sent" is only said when it is certain. Said by mistake, the person sends it twice.
        static void Never_()
        {
            Exception shut = new System.Net.Sockets.SocketException(10061), fell = new System.Net.Sockets.SocketException(10054); Check("servidor que não atendeu: nada saiu", Outbox.Never(new System.Net.Mail.SmtpException("x", new System.Net.WebException("x", shut))) && Outbox.Never(new System.Net.Mail.SmtpException("x", new System.Net.WebException("x", null, System.Net.WebExceptionStatus.NameResolutionFailure, null))));
            Check("linha que caiu no meio da conversa: não dá para saber", !Outbox.Never(new System.Net.Mail.SmtpException("x", new System.IO.IOException("x", fell))) && !Outbox.Never(new System.Net.Mail.SmtpException("x")));
        }
        /// Signs that are not seen, in the name or the subject that a stranger wrote, can turn the line around and show another address.
        static void Turned_()
        {
            DateTime now = new DateTime(2026, 12, 26, 10, 0, 0); string s = Outbox.Tell(Outbox.Order("ana@exemplo.com", "Ana \u202Emoc.olpmexe\u202C", "Re:\u2067 oi\u200F", "Oi", null, now), false); Check("nome e assunto não viram a linha do endereço ao contrário", s.Contains("ana@exemplo.com") && s.IndexOfAny(new char[] { '\u202E', '\u202C', '\u2067', '\u200F' }) < 0); Check("endereço com sinal que não se vê é recusado", !Outbox.Address("ana\u202E@exemplo.com") && !Outbox.Address("a\u200Bna@exemplo.com") && Outbox.Address("ana@exemplo.com"));
        }
        /// Giving the memory of the mouse back writes it too.
        static void Weary_()
        {
            MouseState low = new MouseState { Percent = 6, Power = 0 }, cable = new MouseState { Percent = 6, Power = 1 }; Check("voltar ao original também espera o cabo quando a bateria está no fim", Mice.Weary("undo", low) != null && Mice.Weary("save", low) != null && Mice.Weary("undo", cable) == null && Mice.Weary("undo", new MouseState()) == null);
        }
        /// A mouse that can stop in the middle of everything.
        sealed class Snaps : Logi.IWire, Logi.IEar { public PretendGear G; public volatile bool Dead; public void Send(byte[] b) { if (Dead) throw new InvalidOperationException("teste"); G.Send(b); } public byte[] Hear(int ms) { return G.Hear(ms); } public void Close() { G.Close(); } public void Listen(Action<byte[]> a) { G.Listen(a); } }
        /// The mouse went away with a button held: the key it was holding goes up.
        static void Held2_()
        {
            PretendGear g = new PretendGear(0x2201, 0x8060, 0x8100, 0x8110); Snaps w = new Snaps { G = g }; List<Beat> sent = new List<Beat>(); Mice k = new Mice(null); k.Holding = k.Seldom = 60; k.Idle = delegate { return 0; }; k.Hub = delegate { return false; }; k.Find = delegate { return w.Dead ? null : MouseWire.Find(w); }; k.Doer.Send = delegate(Beat b) { lock (sent) sent.Add(b); }; Func<int, int> count = delegate(int kind) { lock (sent) return sent.FindAll(delegate(Beat b) { return b.Kind == kind; }).Count; }; try
            {
                MouseSetup u = Wish(1600, 1); u.Duties["4"] = Work("key", 0x41); k.Apply(u); bool ready = Soon(delegate { return g.Spy == 1; }); g.Says(0x8110, 0, 8); bool down = Soon(delegate { return count(Beat.Down) == 1; }); w.Dead = true; Check("mouse que some com um botão apertado não deixa a tecla presa", ready && down && Soon(delegate { return count(Beat.Up) == 1; }));
            }
            finally { k.Dispose(); }
        }
        /// In a mouse whose buttons have names, the button of the layer is let go first: the other one is given back while it is still held.
        static void Layer_()
        {
            PretendGear g = new PretendGear(0x2202, 0x8061, 0x1B04); MouseWire m = MouseWire.Find(g); if (m == null) { Check("mouse inventado", false); return; } List<string> heard = new List<string>(); m.Pressed = delegate(int k, bool d) { heard.Add(k + (d ? "+" : "-")); };
            MouseSheet w = new MouseSheet(); w.Duties["82"] = Work("shift"); w.Second["83"] = Work("key", 0x41); w.Repair(); m.Take(w); m.Shift(w, true); g.Says(0x1B04, 0, 0x52, 0, 0x53); m.Shift(w, false); Check("soltar primeiro o botão da camada não deixa o outro preso: " + string.Join(" ", heard.ToArray()), string.Join(" ", heard.ToArray()) == "82+ 83+ 83-" && !g.Taken[0x53]);
        }
        /// A slow effect changes less than what is worth sending: the lights sleep in the meantime.
        static void Nap_() { Check("luz com a vez vencida e nada novo não acorda o processador cem vezes por segundo", Lamps.Nap(-3) == .05 && Lamps.Nap(0) == .05 && Lamps.Nap(.03) == .03 && Lamps.Nap(.001) == .01); }
        // ---- fim
    }
}
