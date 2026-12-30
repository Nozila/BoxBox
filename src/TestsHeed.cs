using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// Who is being talked to: calling it, and only talking of it. What the voice is thinking about, seen and stopped from anywhere. No microphone, no network.
    static partial class Tests
    {
        // the sentence, and what is taken as the request; "nada" when it was not called
        static readonly string[] livre_ = { "box box que horas são|que horas são", "ei box box abre a calculadora|abre a calculadora", "ok, Box Box, qual a temperatura da placa|qual a temperatura da placa", "Box Box|", "oi box box|", "bom dia, Box Box|", "Ô Box Box, toca uma música calma|toca uma música calma", "Box Box me conta uma curiosidade|me conta uma curiosidade", "box box abaixa o volume|abaixa o volume",
            "Vou fazer um café. Box Box, põe um timer de cinco minutos|põe um timer de cinco minutos", "depois a gente vê isso, box box, anota comprar pão|anota comprar pão", "que barulho é esse ei box box que horas são|que horas são", "para, Box Box|para", "é box box quanto é dois mais dois|quanto é dois mais dois",
            "a Ana já começou a usar o Box Box|nada", "eu estava falando do Box Box com o Leo|nada", "todo mundo devia usar o Box Box. Simplifica demais o dia|nada", "o pessoal gosta do Box Box porque é leve|nada", "ontem instalei o Box Box, abre rápido e não trava|nada", "o Box Box é um programa de computador|nada", "o Boxbox é um programa de computador|nada", "acho que com o Box Box a gente ganha tempo|nada", "comprei outra caixa, Box Box, sabe como é|nada", "quem fez o Box Box|nada", "o nome dele é Box Box|nada", "vou para o Box Box|nada", "a ideia é simples, Box Box, e funciona muito bem|nada" };
        static readonly string[] ocupado_ = { "Box Box que horas são|que horas são", "ei box box, abre a calculadora|abre a calculadora", "Box Box, para|para", "box box abaixa o volume|abaixa o volume", "Box Box qual a temperatura do processador|qual a temperatura do processador", "Box Box, você pode abrir o navegador|você pode abrir o navegador", "Box Box me lembra de regar as plantas às oito|me lembra de regar as plantas às oito", "box box faz uma planilha com esses gastos|faz uma planilha com esses gastos",
            "Box Box|nada", "Box Box. Simplifica demais e ajuda todo mundo|nada", "Box Box faz tudo sozinho|nada", "Box Box vai ficar ótimo com isso|nada", "Box Box é o nome do programa|nada", "Box Box simplificar a rotina de quem joga|nada", "Vou fazer um café. Box Box, põe um timer de cinco minutos|nada", "a Ana já começou a usar o Box Box. Que horas são aí|nada", "todo mundo devia usar o Box Box|nada" };
        static void Heed_()
        {
            Wake w = new Wake("Box Box", null); Table("chamar e só falar dele", livre_, w.Match); Table("com outro programa usando o microfone, só nome no começo e pedido claro", ocupado_, delegate(string s) { return w.Match(s, false, true); });
            Table("com um nome escolhido também", new string[] { "Marvin que horas são|que horas são", "Vou sair já. Marvin, abre a calculadora|abre a calculadora", "eu gosto do Marvin porque ele é rápido|nada", "falei com o Marvin|nada" }, new Wake("Marvin", null).Match);
            DateTime t = new DateTime(2026, 5, 4, 14, 0, 0); Diary d = new Diary(); Listener l = new Listener(); Func<string, double, bool, string> hear = delegate(string s, double at, bool busy) { Hint h = l.Hear(s, t.AddSeconds(at), d, w, false, busy); return h == null ? "nada" : h.Kind + ":" + h.Text; };
            Check("nome cortado da frase por um fôlego não é chamado", hear("a gente quer que todo mundo use o", 0, false) == "nada" && hear("Box Box. Simplifica demais o dia", 1.5, false) == "nada"); Check("e um pedido claro depois da frase pendurada ainda vale", hear("eu fui lá buscar o", 20, false) == "nada" && hear("box box que horas são", 21.5, false) == "command:que horas são");
            Check("ditando em outro programa, o nome sozinho só espera um pedido claro", hear("Box Box", 60, true) == "nada" && hear("que horas são", 62, true) == "command:que horas são"); Check("e não toma o resto do ditado", hear("Box Box", 90, true) == "nada" && hear("simplifica demais a vida", 92, true) == "nada" && hear("e que horas são", 99, true) == "nada");
            l.Answered(t.AddSeconds(120), true); Check("depois da resposta, o ditado também não vira conversa", hear("o relatório ficou bom e a Ana gostou", 122, true) == "nada" && hear("qual a temperatura da placa", 124, true) == "command:qual a temperatura da placa"); l.Answered(t.AddSeconds(150), true); Check("sem outro programa ouvindo, a conversa segue como antes", hear("o relatório ficou bom e a Ana gostou", 152, false).StartsWith("command:")); l.Call(t.AddSeconds(200), 10); Check("quem apertou o botão fala como quiser", hear("o relatório da Ana ficou bom", 202, true).StartsWith("command:"));
            Spoken_(); Switched_(); Musing_(); Half_(); Untaken_();
        }
        /// What was handed to an agent that is still being started: nothing takes its place, and a stop takes it back.
        static void Untaken_()
        {
            Reach r = Reach.One; int none = r.Order; r.Request = "abre o relatório da Lua Torta"; r.Send(Reach.Do); bool shown = Reach.Call(Reach.Heard, null, false); Check("um pedido novo por voz não apaga o trabalho que o agente ainda vai pegar", !shown && r.Order == Reach.Do && r.Request == "abre o relatório da Lua Torta");
            r.Send(Reach.Heard); Check("a barra que já vem vindo serve para o seguinte também", Reach.Call(Reach.Heard, null, false) && r.Order == Reach.Heard); r.Send(Reach.Do); Check("parar antes de o agente abrir: ele abre sem nada para fazer", Reach.Stop() && r.Order == 0); Check("e sem nada esperando, não há o que parar", !Reach.Stop());
        }
        /// Where what was said out loud is kept.
        static void Spoken_()
        {
            DateTime n = new DateTime(2026, 5, 4, 10, 0, 0); Diary d = new Diary(); Action<string, bool> say = delegate(string s, bool aloud) { d.Aloud = aloud; d.Heard(true, s, n); d.Heard(false, "Certo.", n); }; say("Abre a loja e compara os preços dos teclados mecânicos", false); string keys = Topic.Now(d); n = n.AddHours(2);
            say("simplifica demais a rotina da casa", true); string loose = Topic.Now(d); Check("voz: sem nada em comum, não entra no assunto de duas horas antes", keys != Topic.Day && loose != keys && loose != Topic.Day && !d.Unsure); Check("e ganha um título que dá para achar: " + Topic.Title(d, loose), Topic.Title(d, loose).ToLowerInvariant().Contains("rotina")); n = n.AddMinutes(1);
            say("e no domingo também", true); Check("mas a continuação, logo depois, fica na mesma", Topic.Now(d) == loose); n = n.AddHours(3); say("e o frete dos teclados mecânicos", true); Check("a palavra traz de volta o assunto antigo", Topic.Now(d) == keys); n = n.AddHours(1); say("beleza", true); Check("palavra solta vai para as perguntas rápidas", Topic.Now(d) == Topic.Day);
            n = n.AddHours(1); d.Quick = false; say("simplifica demais a rotina da casa", false); d.Heard(true, "fundo branco ali", n); Check("quem escreve continua como antes", Topic.Now(d) == loose);
            Diary q = new Diary(); q.Heard(true, "exporta o relatório da Lua Torta", n); string task = Topic.Now(q); if (task == Topic.Day) { q.Into = Topic.New; q.Heard(true, "exporta o relatório da Lua Torta", n); task = Topic.Now(q); } Topic.Get(q, task).Deed = new Deed { Request = "exporta o relatório da Lua Torta", Said = "Não achei o botão.", Time = Store.Stamp(n) }; q.Aloud = true; q.Heard(true, "continua", n.AddHours(2)); Check("“continua” volta ao que parou", Topic.Now(q) == task);
        }
        /// Nothing says that it changed what it did not change, nor changes what nobody asked for.
        static void Switched_()
        {
            Table("dizer que ligou ou mudou é dizer que fez", new string[] { "Modo normal ligado.|sim", "Modo normal ligado|sim", "Pronto, overlay desativado.|sim", "Modo de economia ativado! Quer mais alguma coisa?|sim", "O overlay está ligado.|não", "Com o overlay ligado, o FPS cai um pouco.|não", "Deixe o G-Sync ligado.|não", "O modo normal já estava ligado.|não", "Monitor ligado na placa certa.|não" }, delegate(string s) { return Brain.Claims(s) ? "sim" : "não"; });
            Diary d = new Diary(); Around a = new Around(); a.Config.Repair(); a.Now = new DateTime(2026, 5, 4, 10, 0, 0); a.Read = delegate { return d; }; a.Edit = delegate(Action<Diary> c) { c(d); }; Func<string, string, string> tool = delegate(string asked, string order) { return new Kit(a, asked).Run("ajustar_box_box", Ai.Map("pedido", order)); };
            Reply same = Brain.Rules("modo normal", d, a); Check("já estava assim: não diz que mudou: " + same.Text, same.Text.Contains("Não mudei nada") && !d.Dirty); string no = tool("simplifica demais a rotina da casa", "modo discreto"); Check("o que a pessoa não pediu, a IA não muda", d.Setup.Mode == "normal" && no.StartsWith("A pessoa não pediu"));
            tool("entra no modo discreto por favor", "modo discreto"); Check("o que ela pediu, muda", d.Setup.Mode == "quiet"); d.Setup.Mode = "normal"; d.Heard(true, "tem muito aviso na tela", a.Now); d.Heard(false, "Quer que eu entre no modo discreto?", a.Now); tool("sim", "modo discreto"); Check("e o que ela aceitou também", d.Setup.Mode == "quiet"); d.Setup.Mode = "normal"; tool("sim", "modo economia"); Check("um sim vale só para o que foi perguntado", d.Setup.Mode == "normal");
        }
        /// What is being thought, seen from another process, and stopping it without touching what else uses the same AI.
        static void Musing_()
        {
            string was = Musing.Channel; Func<DateTime> clock = Musing.Clock; DateTime now = new DateTime(2026, 5, 4, 10, 0, 0, DateTimeKind.Utc); try
            {
                Musing.Channel = "BoxBox.Teste." + Guid.NewGuid(); Musing.Clock = delegate { return now; }; using (Musing a = new Musing()) using (Musing b = new Musing())
                {
                    Check("sem pedido, nada a mostrar", !b.Live && !b.Fresh && b.Asked == ""); int one = a.Begin(Musing.Thinking, "Compara dois teclados", "Lua 4B, neste computador"); now = now.AddSeconds(12); Check("outro processo vê o que ele entendeu, quem pensa e há quanto tempo", b.Live && b.Fresh && b.Id == one && b.Asked == "Compara dois teclados" && b.Who.StartsWith("Lua 4B") && Musing.Tell(b.State, b.Seconds, b.Step) == Lang.T("Pensando há ") + "12 s"); a.Step = "Buscando na web…"; Check("e o que está demorando: " + Musing.Tell(b.State, 75, b.Step), Musing.Tell(b.State, 75, b.Step) == Lang.T("Pensando há ") + "1 min 15 s. Buscando na web.");
                    b.Stop(); Check("o botão Parar chega a quem pensa", a.Stopping); a.End(Musing.Halted, "Parei."); Check("parou, e o tempo parou junto", !a.Stopping && !b.Live && b.Said == "Parei." && b.Seconds == 12); now = now.AddSeconds(90); bool still = b.Fresh; now = now.AddSeconds(40); Check("até dois minutos depois, abrir o programa cai nele; depois não", still && !b.Fresh);
                    int two = a.Begin(Musing.Thinking, "Outro pedido", ""); Check("parar o de antes não para o novo", two != one && !a.Stopping && b.Said == ""); string much = new string('é', 30000); a.Answer(much); Check("resposta enorme não estraga o resto", b.Said.Length > 1000 && b.Said.Trim('é') == "" && b.Asked == "Outro pedido");
                }
            }
            finally { Musing.Channel = was; Musing.Clock = clock; }
            Tether one_ = new Tether(), two_ = new Tether(); bool inside = false, far = false; System.Threading.ManualResetEvent done = new System.Threading.ManualResetEvent(false); one_.Hold<int>(delegate { inside = Tether.Now == one_; System.Threading.ThreadPool.QueueUserWorkItem(delegate { far = Tether.Now == one_; done.Set(); }); return 0; }); done.WaitOne(5000); Check("o cabo acompanha os fios que o trabalho abre, e só eles", inside && far && Tether.Now == null);
            int code = 0; one_.Cut(); bool other = two_.Hold<bool>(delegate { return Flight.Shut; }), mine = one_.Hold<bool>(delegate { return Flight.Shut; }); try { one_.Hold<int>(delegate { Flight.Out((System.Net.HttpWebRequest)System.Net.WebRequest.Create("http://127.0.0.1:9/")); return 0; }); } catch (AiError e) { code = e.Code; } Check("parar um não fecha a porta dos outros", mine && !other && !Flight.Shut && code == -9);
            Diary d = new Diary(); Around r = new Around(); int wrote = 0; r.Edit = delegate(Action<Diary> c) { wrote++; c(d); }; two_.Tie(r); r.Edit(delegate { }); two_.Cut(); code = 0; try { r.Edit(delegate { }); } catch (AiError e) { code = e.Code; } Check("depois de parar, nada mais é escrito", wrote == 1 && code == -9);
            Errand x = new Errand("compara dois teclados"); bool first = x.Stop(), again = x.End(); Errand y = new Errand("que horas são"); bool ended = y.End(), late = y.Stop(); Check("ou responde ou para, nunca os dois", first && !again && x.Tether.Gone && ended && !late && !y.Tether.Gone);
        }
        /// What stopped halfway belongs to the work that stopped, and what the person stopped is no problem.
        static void Half_()
        {
            DateTime n = new DateTime(2026, 5, 4, 10, 0, 0); Func<string, bool, string, Line> line = delegate(string s, bool mine, string steps) { return new Line { Text = s, Mine = mine, Steps = steps, Time = Store.Stamp(n) }; }; List<Line> l = new List<Line> { line("Exporta o relatório da Lua Torta", true, null), line("Cheguei até aqui: abri o arquivo. Daí não achei o botão.", false, "a1"), line("Que horas são?", true, null), line("São três da tarde.", false, null) };
            Deed d = new Deed { Request = "exporta o relatório da Lua Torta", Said = "Cheguei até aqui: abri o arquivo. Daí não achei o botão.", Time = Store.Stamp(n) }; Check("o botão de continuar fica na resposta do trabalho que parou, não na última", Ui.EndOf(d, l) == 1 && Ui.EndOf(null, l) == -1); d.Steps = "a1"; d.Said = "outra coisa"; Check("os passos dizem qual é, mesmo com outras palavras", Ui.EndOf(d, l) == 1); d.Steps = "zz"; Check("e sem achar qual é, não aparece em lugar nenhum", Ui.EndOf(d, l) == -1);
            Func<Deed, string> half = delegate(Deed x) { return x.Half ?? "nada"; }; Check("parou sem a pessoa querer: aparece", half(d) == Lang.T("Parou no meio") && half(new Deed { Question = "Qual pasta?" }) == Lang.T("Espera a sua resposta")); Check("parou porque ela mandou, ou terminou bem: não é pendência", half(new Deed { Quit = true, Said = "Parei no terceiro passo." }) == "nada" && half(new Deed { Said = Lang.T("Parei. Nada mais vai ser feito.") }) == "nada" && half(new Deed { Good = true }) == "nada" && new Deed { Quit = true }.Halted);
            Diary q = new Diary(); q.Deed = new Deed { Request = "x", Quit = true, Steps = "a1" }; Diary back = Diary.Parse(q.Json()); Check("isso continua valendo depois de fechar e abrir", back.Deed.Halted && back.Deed.Steps == "a1");
        }
    }
}
