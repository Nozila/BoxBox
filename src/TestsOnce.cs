using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// A request with a number acts once, and what was cut in the middle is never done again by itself.
        static void Once_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Mail mail = null; string was = Telegram_.Home; try
            {
                Func<Once> open = delegate { Once o = new Once(new Vault<Asks>("p.dat", "BoxBox.Teste." + Guid.NewGuid())); o.Look(dir); return o; }; DateTime now = new DateTime(2026, 3, 2, 10, 0, 0); Once a = open(); Check("pedido novo é feito", a.Enter("x1", "s", now) == null); Check("o mesmo, no meio, não é feito outra vez", a.Enter("x1", "s", now) == "doing");
                Asked got = null; Thread second = new Thread(delegate() { got = a.Wait("x1", 5000); }); second.Start(); a.Leave("x1", 200, "{\"ok\":true}"); second.Join(6000); Check("quem repete espera e recebe a mesma resposta", got != null && got.State == "done" && got.Code == 200 && got.Said == "{\"ok\":true}"); Check("o mesmo número com outro pedido é recusado", a.Enter("x1", "outro", now) == "other");
                a.Enter("x2", "s", now); Once b = open(); Check("programa reaberto: o que terminou continua terminado", b.Enter("x1", "s", now) == "done" && b.Get("x1").Said == "{\"ok\":true}"); Check("e o que ficou no meio vira “não sei”, sem repetir", b.Enter("x2", "s", now) == "doubt"); a.Enter("x3", "s", now); a.Broke("x3"); Check("falha no meio também é “não sei”", a.Enter("x3", "s", now) == "doubt");
                Check("o que nunca chegou é dito assim, e chegando atrasado não age", a.Sure("x4", now).State == "void" && a.Enter("x4", "s", now) == "void"); Check("passados os dias, o número é esquecido", a.Enter("x5", "s", now.AddDays(Once.Days + 1)) == null && open().Get("x1") == null); for (int i = 0; i < 12; i++) a.Enter("y" + i, "s", now.AddDays(4)); a.Leave("y0", 200, new string('a', Once.Short + 1)); Check("resposta comprida não fica guardada", a.Get("y0").State == "done" && a.Get("y0").Said == null);

                // ---- the page: straight to the panel, twice with the same number
                Ai.Use(dir); List<string> pressed = new List<string>(); mail = Desk_(dir, delegate { return Ui.Example(true); }, pressed); Phones.Box.Edit(delegate(Phones x) { x.Door.On = true; x.Door.Port = 18787; x.Door.Fresh(DateTime.Now); }); mail.Look(); int port = mail.PanelPort, code; string post = "X-Box: 1\r\nContent-Type: application/json\r\n", r = Http_(port, "POST", "/api/pair", post, "{\"code\":\"" + Phones.Box.Now.Door.Code + "\",\"who\":\"celular\"}", out code), me = "Cookie: " + Regex_(r, "Set-Cookie: (box=[^;]+)") + "\r\n" + post, file = Path.Combine(dir, Diary.Name); Func<string, string> num = delegate(string n) { return me + "X-Num: " + n + "\r\n"; };
                const string fan = "{\"page\":\"fans\",\"name\":\"Máximo sempre\"}"; Http_(port, "POST", "/api/press", num("botao-000001"), fan, out code); int one = code; Http_(port, "POST", "/api/press", num("botao-000001"), fan, out code); Check("o mesmo toque recebido duas vezes aperta uma vez, com a mesma resposta", one == 200 && code == 200 && pressed.Count == 1); Http_(port, "POST", "/api/press", num("botao-000002"), fan, out code); Check("outro toque é outro pedido", code == 200 && pressed.Count == 2); Http_(port, "POST", "/api/press", num("botao-000001"), "{\"page\":\"fans\",\"name\":\"x\"}", out code); Check("número reaproveitado para outra coisa não vale", code == 400 && pressed.Count == 2); Http_(port, "POST", "/api/press", num("curto"), fan, out code); Check("número torto é recusado", code == 400 && pressed.Count == 2);
                Http_(port, "POST", "/api/press", num("botao-000003"), "{\"page\":\"x\",\"name\":\"y\"}", out code); one = code; Http_(port, "POST", "/api/press", num("botao-000003"), "{\"page\":\"x\",\"name\":\"y\"}", out code); Check("um não também se repete igual", one == 409 && code == 409);
                Http_(port, "POST", "/api/say", num("conversa-0001"), "{\"text\":\"quanto é 8 + 8\"}", out code); Http_(port, "POST", "/api/say", num("conversa-0001"), "{\"text\":\"quanto é 8 + 8\"}", out code); Soon_(delegate { return Diary.Load(file).Talk.Count >= 2 && !mail.Working; }); Check("a mesma mensagem duas vezes entra uma vez na conversa", code == 200 && Diary.Load(file).Talk.Count == 2);
                r = Http_(port, "POST", "/api/sure", me, "{\"n\":\"conversa-0001\"}", out code); Check("o celular pergunta o que foi feito de um pedido", code == 200 && r.Contains("\"state\":\"done\"")); r = Http_(port, "POST", "/api/sure", me, "{\"n\":\"nunca-chegou1\"}", out code); Check("e sabe quando ele não chegou", r.Contains("\"state\":\"void\"")); r = Http_(port, "POST", "/api/press", num("nunca-chegou1"), fan, out code); Check("chegando depois disso, não age", code == 202 && r.Contains("\"void\"") && pressed.Count == 2); Http_(port, "POST", "/api/sure", post, "{\"n\":\"conversa-0001\"}", out code); Check("sem chave, não pergunta", code == 401);
                string cut = Once.Key(Phones.Box.Now.Door.Guests[0].Print, "caiu-no-meio1"); Once.Box.Enter(cut, "x", DateTime.Now); Once.Box.Broke(cut); r = Http_(port, "POST", "/api/sure", me, "{\"n\":\"caiu-no-meio1\"}", out code); Check("o que caiu no meio volta como “não sei”", r.Contains("\"state\":\"doubt\"")); Phones.Box.Edit(delegate(Phones x) { x.Door.On = false; }); mail.Look();

                // ---- a messenger that delivers the same message again
                using (Server_ s = new Server_())
                {
                    Telegram_.Home = s.At.TrimEnd('/'); List<string> all = new List<string>(), sent = new List<string>(); int twice = 0, last = 0, asks = 0; s.Answer = delegate(string path, string body)
                    {
                        string what = path.Substring(path.LastIndexOf('/') + 1); if (what == "getUpdates") { string l = ""; lock (all) { asks++; if (twice > 0) { twice--; last = 500; } else last = Convert.ToInt32(Ai.Get(Ai.Js().DeserializeObject(body), "offset")); for (int i = 0; i < all.Count; i++) if (500 + i >= last) l += (l == "" ? "" : ",") + "{\"update_id\":" + (500 + i) + "," + all[i] + "}"; } if (l == "") Thread.Sleep(20); return "{\"ok\":true,\"result\":[" + l + "]}"; } if (what == "sendMessage") lock (sent) sent.Add(Ai.Get(Ai.Js().DeserializeObject(body), "text") as string); return "{\"ok\":true,\"result\":true}";
                    };
                    Func<string, string> msg = delegate(string text) { return "\"message\":{\"from\":{\"id\":1},\"chat\":{\"id\":1,\"type\":\"private\"},\"date\":" + (int)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds + ",\"text\":" + Ai.Js().Serialize(text) + "}"; }; Func<int> count = delegate { lock (sent) return sent.Count; };
                    // One message was already in the middle when the program closed.
                    Vault<Asks> before = new Vault<Asks>("pedidos.dat", "BoxBox.Pedidos"); before.Look(dir); before.Edit(delegate(Asks x) { x.All.Add(new Asked { Id = "telegram/77-500", Sum = "", Time = Store.Stamp(DateTime.Now), Run = "outra", State = "doing" }); }); lock (all) all.Add(msg("me lembra de regar a horta em 5 minutos"));
                    Phones.Box.Edit(delegate(Phones x) { x.All.Add(new Phone { Id = "telegram", On = true, Token = "77:" + new string('B', 35), BotId = "77", To = "1", User = "1" }); }); mail.Look(); Check("mensagem que ficou no meio não é refeita, e ele diz que não sabe", Soon_(delegate { return count() == 1; }) && sent[0].Contains("Não sei se foi feito") && Diary.Load(file).Alarms.Count == 0);
                    lock (all) { all.Add(msg("me lembra de beber água em 5 minutos")); } Soon_(delegate { return count() == 2; }); lock (all) twice = 3; Phones.Box.Edit(delegate(Phones x) { x.Get("telegram").Token = "77:" + new string('C', 35); }); mail.Look(); int from; lock (all) from = asks; Soon_(delegate { lock (all) return asks > from + 4; }); Check("entregue de novo pelo serviço, faz e responde uma vez só", count() == 2 && Diary.Load(file).Alarms.Count == 1); Phones.Box.Edit(delegate(Phones x) { x.All.Clear(); }); mail.Look();
                }

                Slip slip = new Slip(); List<int> went = new List<int>(); int fail = 1; Action send = delegate { for (int i = 0; i < 3; i++) { int k = i; slip.Part(delegate { if (k == fail) throw new PhoneError(500, "x", 0, false); went.Add(k); }); } }; try { slip.Again(); send(); } catch (PhoneError) { } fail = -1; slip.Again(); send(); Check("mensagem em partes que falhou no meio continua de onde parou", string.Join(",", went.ConvertAll<string>(delegate(int i) { return i.ToString(); }).ToArray()) == "0,1,2");
                slip = new Slip(); went.Clear(); string first = null; Action<double> go = delegate(double safe) { slip.Again(); for (int i = 0; i < 3; i++) { int k = i; slip.Part(delegate { if (k == 1) first = first ?? slip.Key; if (k == fail) { if (first != slip.Key) went.Add(99); went.Add(k); throw new PhoneError(0, "x", 0, false) { Doubt = true }; } went.Add(k); }, safe); } }; Func<string> all_ = delegate { return string.Join(",", went.ConvertAll<string>(delegate(int i) { return i.ToString(); }).ToArray()); };
                fail = 1; go(0); go(0); Check("parte que pode ter chegado não vai de novo sozinha, e o resto segue", all_() == "0,1,2" && slip.Lost.Count == 1 && slip.Lost[0] == 1); fail = -1; slip.Redo(); go(0); Check("a pessoa pediu: vai só a que estava em dúvida", all_() == "0,1,2,1" && slip.Lost.Count == 0);
                slip = new Slip(); went.Clear(); first = null; fail = 1; bool again = false; try { go(60); } catch (PhoneError e) { again = !e.Doubt && !e.Final; } fail = -1; go(60); Check("onde o serviço conhece o número, tenta de novo com o mesmo", again && all_() == "0,1,1,2" && slip.Lost.Count == 0); slip = new Slip(); went.Clear(); first = null; fail = 1; try { go(.2); } catch (PhoneError) { } Thread.Sleep(300); fail = -1; go(.2); Check("e passado o tempo dele, não arrisca", all_() == "0,1,2" && slip.Lost.Count == 1);
            }
            finally { Telegram_.Home = was; if (mail != null) mail.Dispose(); for (int i = 0; i < 20; i++) try { Directory.Delete(dir, true); break; } catch (IOException) { Thread.Sleep(50); } }
        }

        /// How the agent is going, seen from far: kinds of action, a limit, and never a word of the person or of the screen.
        static void Gist_()
        {
            Check("a frase do agente só escolhe o tipo", Gist.Of(Lang.T("Clicando em ") + "Conta da Marina") == Gist.Clicks && Gist.Of(Lang.T("Escrevendo em ") + "Senha") == Gist.Writes && Gist.Of(Lang.T("Abrindo ") + "x") == Gist.Opens && Gist.Of("segredo 4821") == Gist.Works && Gist.Of(null) == Gist.Works);
            byte[] ring = new byte[Gist.Room]; int n = 0; Action<byte> put = delegate(byte k) { ring[n++ % Gist.Room] = k; }; Gist f = new Gist(); Func<string> list = delegate { List<string> l = new List<string>(); foreach (object o in Ai.List(Ai.Get(f.Tell(), "list"))) l.Add((string)o); return string.Join("|", l.ToArray()); };
            f.Take(n, ring, false, false); Check("sem tarefa, nada a contar", f.Tell() == null && f.Brief == "" && !f.Broke); foreach (byte k in new byte[] { Gist.Began, Gist.Thinks, Gist.Opens, Gist.Thinks, Gist.Clicks, Gist.Thinks, Gist.Clicks, Gist.Writes }) put(k); f.Take(n, ring, true, true); Check("o que foi feito, em poucas palavras: " + list(), list() == "Começou|Abrindo um programa ou uma página|Clicando (2×)|Escrevendo" && f.Now == "Escrevendo"); put(Gist.AsksOk); f.Take(n, ring, true, true); Check("diz que perguntou, sem a pergunta", list().EndsWith("|Perguntou se pode seguir")); put(Gist.Back); put(Gist.Done); f.Take(n, ring, false, true); Check("e que terminou", list().EndsWith("|Voltou ao trabalho|Terminou") && f.Over && !f.Broke);
            put(Gist.Began); f.Take(n, ring, true, true); Check("tarefa nova começa do zero", list() == "Começou"); for (int i = 0; i < Gist.Room + 5; i++) put(i % 2 == 0 ? Gist.Clicks : Gist.Keys); f.Take(n, ring, true, true); Check("o que ninguém viu é avisado no lugar: " + list().Substring(0, 30), list().StartsWith("Começou|Faltou ver 5 passos|")); for (int i = 0; i < 60; i++) { put(i % 2 == 0 ? Gist.Drags : Gist.Scrolls); f.Take(n, ring, true, true); } Check("a lista tem limite, e diz quantos ficaram de fora", Ai.List(Ai.Get(f.Tell(), "list")).Length == Gist.Most && (int)Ai.Get(f.Tell(), "cut") > 0);
            f.Take(n, ring, true, false); f.Take(n, ring, true, false); Check("agente que some no meio não vira “terminou”", f.Broke && Ai.List(Ai.Get(f.Tell(), "list")).Length > 0 && list().EndsWith("Parou sem avisar") && (Ai.Get(f.Tell(), "broke") as string).Contains("Não sei se o último passo")); f.Next(); Check("e o próximo pedido não herda isso", !f.Broke && f.Tell() == null); Gist late = new Gist(); late.Take(n, ring, true, true); Check("quem chega no meio não ouve falar de tarefas antigas", !Ai.Js().Serialize(late.Tell()).Contains("Faltou")); n = 0; put(Gist.Began); f.Take(n, ring, true, true); Check("programa reaberto conta de novo", list() == "Começou");
            Reach r = Reach.One; int was = r.Marks, state = r.State; r.State = Reach.Off; r.State = Reach.Running; r.Mark(Gist.Clicks); r.Sure = true; r.State = Reach.Asking; r.State = Reach.Running; r.State = Reach.Off; byte[] b = r.Ring; Func<int, byte> at = delegate(int i) { return b[(was + i) % Gist.Room]; }; Check("as partes do programa passam só números", r.Marks == was + 4 && at(0) == Gist.Began && at(1) == Gist.Clicks && at(2) == Gist.AsksOk && at(3) == Gist.Back); r.State = state;
        }

        /// A connection of invention: so much at a time, so long to cross. Says how long each picture took to be painted.
        static List<double> Road_(Rhythm p, Func<double, double> width, double base_, double seconds, bool adapts, out int sent)
        {
            double[] weight = { 260000, 150000, 100000, 65000, 26000, 14000 }; List<double> took = new List<double>(); List<double[]> way = new List<double[]>(); double free = 0, last = -999; sent = 0; for (double t = 0; t < seconds * 1000; t++)
            {
                while (way.Count > 0 && way[0][1] <= t) { double[] x = way[0]; way.RemoveAt(0); took.Add(x[1] - x[0]); p.Heard(x[1] - x[0], (int)x[2]); if (way.Count > 0) p.Late((int)way[0][3], t - way[0][0]); }
                if (t - last < p.Every || way.Count >= (adapts ? p.Ahead : 3)) continue; double w = weight[adapts ? p.Level : 2]; free = Math.Max(free, t) + w / width(t); way.Add(new double[] { t, free + base_, w, ++sent }); last = t;
            }
            return took;
        }
        static double Last_(List<double> l) { int n = Math.Max(1, l.Count / 4); double s = 0; for (int i = l.Count - n; i < l.Count; i++) s += l[i]; return s / n; }
        /// The live picture on a bad network: the delay does not grow, and the picture comes back when the network does. All with an invented clock.
        static void Pace_()
        {
            int n; List<double> good = Road_(new Rhythm(), delegate { return 20000; }, 20, 20, true, out n); Check("rede boa: " + n + " quadros em 20 s, atraso de " + (int)Last_(good) + " ms", n > 500 && Last_(good) < 90);
            int fixed_; double held = Last_(Road_(new Rhythm(), delegate { return 300; }, 40, 30, false, out fixed_)); Rhythm slow = new Rhythm(); List<double> bad = Road_(slow, delegate { return 300; }, 40, 30, true, out n); Check("rede lenta: atraso de " + (int)Last_(bad) + " ms, contra " + (int)held + " sem adaptar", Last_(bad) < held / 3 && n > fixed_);
            Rhythm p = new Rhythm(); List<double> fell = Road_(p, delegate(double t) { return t < 10000 ? 20000 : t < 30000 ? 250 : 20000; }, 30, 60, true, out n); double worst = 0; foreach (double d in fell) worst = Math.Max(worst, d); Check("rede que piora e melhora: o pior foi " + (int)worst + " ms, e a qualidade volta (" + p.Level + ")", worst < 3500 && p.Level <= 1 && Last_(fell) < 120); /* the worst are the three that were already on the way */ double calm = Last_(Road_(new Rhythm(), delegate(double t) { return t < 10000 ? 20000 : 250; }, 30, 30, true, out n)); Check("e enquanto ela está ruim, o atraso não cresce: " + (int)calm + " ms", calm < 400);
            Rhythm m = new Rhythm(); for (int i = 0; i < 20; i++) m.Heard(30, 9000); int full = m.Mend; for (int i = 0; i < 3; i++) m.Mended(600); int few = m.Mend; for (int i = 0; i < 40; i++) m.Mended(40); Check("a nitidez volta aos poucos quando pesa (" + full + ", " + few + ", " + m.Mend + ")", full == 80 && few <= 10 && m.Mend == 80);
            Rhythm l = new Rhythm(); l.Late(1, 9000); for (int i = 0; i < 40; i++) l.Heard(30, 50000); int top = l.Level; l.Late(5, 500); l.Late(5, 900); Check("quadro que demora já baixa a qualidade, uma vez só", top == 0 && l.Level == 1);
            using (Seat_ s = new Seat_(new System.Drawing.Rectangle(0, 0, 320, 200)))
            {
                s.Enter(); Shake_(11); s.Say("look", "\"k\":1,\"a\":0"); int first = s.Raw == null ? -1 : BitConverter.ToUInt16(s.Raw, 2); s.Say("look", "\"k\":1,\"a\":1"); System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 2; i < 12 && s.Raw != null && BitConverter.ToUInt16(s.Raw, 2) > 0; i++) { w.Restart(); s.Say("look", "\"k\":1,\"a\":" + i); } Check("tela parada: depois de nítida, nada mais é mandado (" + first + " pedaço, " + w.ElapsedMilliseconds + " ms de espera)", first > 0 && s.Raw != null && BitConverter.ToUInt16(s.Raw, 2) == 0 && s.Raw.Length < 60 && w.ElapsedMilliseconds > 2000);
            }
        }
    }
}
