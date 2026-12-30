using System;
using System.Collections.Generic;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        static readonly Mood[] every_ = (Mood[])Enum.GetValues(typeof(Mood));
        /// Each face is another one also where it is smallest, and none of the ones for something wrong looks like a party.
        static void Faces_()
        {
            string near = "", nameless = "", gay = ""; Skin k = Palette.All[0].Dark; HashSet<string> names = new HashSet<string>(); for (int i = 0; i < every_.Length; i++) { for (int j = i + 1; j < every_.Length; j++) { int far = MarkSheet.Apart(24, every_[i], every_[j]); if (far < 8) near += " " + every_[i] + "=" + every_[j] + " (" + far + ")"; } if (Moods.Name(every_[i]) == "" || Moods.When(every_[i]) == "" || !names.Add(Moods.Name(every_[i]))) nameless += " " + every_[i]; }
            Check("cada expressão se distingue a 24 px, sem contar a cor da faixa" + near, near == ""); Check("toda expressão tem nome e quando aparece" + nameless, nameless == ""); foreach (Mood m in new Mood[] { Mood.Sheepish, Mood.Hurt, Mood.Startled, Mood.Doubt, Mood.Wary, Mood.Hot, Mood.Tired }) if (k.Band(m) == k.Band(Mood.Better) || k.Band(m) == k.Band(Mood.Record)) gay += " " + m; Check("cara de erro nunca usa a cor de coisa boa" + gay, gay == "");
        }
        /// From one to another, by hand, at the pace of the clock: it arrives, it can be interrupted, and then it stands still.
        static void Passing_()
        {
            string wrong = "", busy = ""; int cut = 0, most = 0; Exception bad = null; Thread ui = new Thread(delegate()
            {
                try
                {
                    foreach (Mood m in every_)
                    {
                        Face f = new Face(); f.Width = f.Height = 108; f.Measure(new System.Windows.Size(108, 108)); f.Arrange(new System.Windows.Rect(0, 0, 108, 108)); f.Mood_(Mood.Thinking); double t = 0; while (t < 1.2) f.Move(t += .033); f.Mood_(m); while (t < 1.29) f.Move(t += .033); f.Mood_(Mood.Calm); f.Mood_(m); while (t < 3) f.Move(t += .033); if (f.Shown != m) wrong += " " + m; int was = f.Draws; double from = t; while (t < from + 6) f.Move(t += .033); double each = (f.Draws - was) / 6.0; most = Math.Max(most, (int)Math.Ceiling(each)); if (each > 16) busy += " " + m + " (" + each.ToString("0") + ")";
                    }
                    Face quick = new Face(); quick.Width = quick.Height = 108; quick.Measure(new System.Windows.Size(108, 108)); quick.Arrange(new System.Windows.Rect(0, 0, 108, 108)); double at = 0; foreach (Mood m in every_) { quick.Mood_(m); quick.Move(at += .033); } quick.Mood_(Mood.Proud); while (at < 3) quick.Move(at += .033); cut = quick.Shown == Mood.Proud ? 1 : 0;
                }
                catch (Exception e) { bad = e; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            }); ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); bool ended = ui.Join(60000);
            Check("toda expressão chega, mesmo interrompida no meio" + wrong + (bad == null ? "" : ": " + bad), ended && bad == null && wrong == ""); Check("trocar de expressão a cada quadro termina na última", cut == 1); Check("nenhuma desenha sem parar, a que mais desenha faz " + most + " por segundo" + busy, busy == "");
        }
        /// Out of sight, a change of mood draws nothing until somebody can see it, and without animations it is only another still face.
        static void Unseen_()
        {
            Exception bad = null; int hidden = -1, seen = -1, still = -1; bool one = false; Thread ui = new Thread(delegate()
            {
                try
                {
                    System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly; System.Windows.Interop.HwndSourceParameters p = new System.Windows.Interop.HwndSourceParameters("BoxBox.Teste.Escondido", 200, 200); p.WindowStyle = 0; using (System.Windows.Interop.HwndSource s = new System.Windows.Interop.HwndSource(p))
                    {
                        System.Windows.Controls.Grid all = new System.Windows.Controls.Grid(), g = new System.Windows.Controls.Grid(); all.Children.Add(g); Face f = new Face(); f.Width = f.Height = 104; g.Children.Add(f); s.RootVisual = all; all.UpdateLayout(); Wait_(50); g.Visibility = System.Windows.Visibility.Hidden; int from = f.Draws; foreach (Mood m in every_) f.Mood = m; f.Mood = Mood.Proud; Wait_(200); hidden = f.Draws - from; from = f.Draws; g.Visibility = System.Windows.Visibility.Visible; Wait_(50); seen = f.Shown == Mood.Proud ? f.Draws - from : -2; from = f.Draws; f.Mood = Mood.Thinking; Wait_(1600); still = f.Shown == Mood.Thinking ? f.Draws - from : -2;
                        Face low = new Face(), high = new Face(); low.Width = low.Height = high.Width = high.Height = 26; low.Rank = 1; high.Rank = 9; System.Windows.Controls.TextBlock star = new System.Windows.Controls.TextBlock(); low.Stand = star; System.Windows.Controls.StackPanel both = new System.Windows.Controls.StackPanel(); both.Children.Add(low); both.Children.Add(star); System.Windows.Controls.Grid top = new System.Windows.Controls.Grid(); top.Children.Add(high); all.Children.Add(both); all.Children.Add(top); Wait_(120); one = high.IsVisible && !low.IsVisible && star.IsVisible && !f.IsVisible; g.Visibility = top.Visibility = System.Windows.Visibility.Collapsed; Wait_(120); one &= low.IsVisible && !star.IsVisible;
                    }
                }
                catch (Exception e) { bad = e; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            }); ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); bool ended = ui.Join(20000); Check("escondido, mudar de expressão não desenha nada (" + hidden + ") e ao aparecer desenha uma vez (" + seen + ")" + (bad == null ? "" : ": " + bad), ended && bad == null && hidden == 0 && seen == 1); Check("sem animações, trocar é um desenho só (" + still + ")", still == 1); Check("dois rostos na mesma tela: fica o que importa mais, e o outro vira o sinal dele", one);
        }
        /* [temper */
        /// What is going on, and the face that goes with it: the whole table.
        static void Temper_()
        {
            Action<string, string[], Func<string, Mood>> table = delegate(string name, string[] rows, Func<string, Mood> face) { string bad = ""; foreach (string x in rows) { int i = x.LastIndexOf('|'); Mood got = face(x.Substring(0, i)); if (got.ToString() != x.Substring(i + 1)) bad += " [" + x + " deu " + got + "]"; } Check(name + bad, bad == ""); };
            table("cada passo do agente tem a cara dele", new string[] { "Pensando|Thinking", "Abrindo Spotify|Curious", "Olhando a tela|Curious", "Olhando de perto|Curious", "Clicando em Exportar|Intent", "Escrevendo em Mensagem|Intent", "Apertando ctrl+s|Intent", "Rolando a tela|Intent", "Arrastando a capa|Intent", "Esperando a página|Calm", "Desenhando a casa|Drawing", "Pintando, camada 2 de 4|Drawing", "Pensando no desenho|Drawing", "Pesquisando como fazer|Searching", "Comparando: teclados|Searching", "Buscando na web…|Searching", "Procurando no Spotify…|Searching", "Lendo a lista|Reading", "Lendo a página…|Reading", "Lendo exemplo.com (1 de 3)|Reading", "A tela mudou, olhando de novo|Curious", "Conferindo se terminou|Curious", "Montando o plano|Intent", "|Thinking", "Outra coisa qualquer|Thinking" }, delegate(string s) { return Temper.Working(s, false); });
            Check("com outro pedido na espera ele tem pressa, faça o que fizer", Temper.Working("Clicando em Exportar", true) == Mood.Hurry && Temper.Working("Pensando", true) == Mood.Hurry);
            table("cada pergunta tem a cara dela", new string[] { "Enter aqui pode enviar a mensagem. Envio?|Waiting", "Clicar em “Comprar” em loja.exemplo? Isso pode gastar R$ 80,00. Confira na tela.|Wary", "Clicar em “Assinar” em loja.exemplo? Não vi um total aqui, então confira se isso já cobra.|Wary" }, delegate(string s) { return Temper.Asking(s, true); }); Check("quando faltam palavras ele fica em dúvida", Temper.Asking("Qual Rafa: o do trabalho ou o do vôlei?", false) == Mood.Doubt);
            Check("o fim: conferido, só feito, errou, parou porque pediram", Temper.Ended("Pronto.", true, false, true) == Mood.Proud && Temper.Ended("Pronto.", true, false, false) == Mood.Better && Temper.Ended("Não achei o botão.", false, false, false) == Mood.Sheepish && Temper.Ended("Parei. Nada mais vai ser feito.", false, true, false) == Mood.Calm && Temper.Ended("O último passo de uma compra ou pagamento é seu. Deixei tudo pronto até aqui.", false, false, false) == Mood.Wary);
            string glad = ""; foreach (string say in new string[] { "Não consegui a resposta agora. Tente de novo.", "Algo deu errado e eu parei: IOException.", "O Windows não deixou abrir o agente.", "Outro programa está usando o arquivo da conversa. Tente de novo.", "A resposta não chegou. Tente de novo." }) foreach (Mood m in new Mood[] { Temper.Ended(say, true, false, true), Temper.Said(say, null, false, 0, 0, false, Mood.Happy), Temper.Said(say, "ok", true, 3, 3, false, Mood.Happy), Temper.Said(say, "fail", false, 0, 0, false, Mood.Calm) }) if (m != Mood.Sheepish) glad += " [" + say + " deu " + m + "]"; Check("quem errou nunca fica contente, nem quando o resto diz que deu certo" + glad, glad == "");
            Check("a cara ao lado da resposta", Temper.Said("Oi.", null, false, 0, 0, false, Mood.Calm) == Mood.Calm && Temper.Said("Combinado.", null, false, 0, 0, false, Mood.Wink) == Mood.Wink && Temper.Said("Pensando…", null, false, 0, 0, false, Mood.Thinking) == Mood.Calm && Temper.Said("O texto.", null, false, 4, 4, false, Mood.Calm) == Mood.Proud && Temper.Said("O texto.", null, false, 3, 4, false, Mood.Calm) == Mood.Calm && Temper.Said("Qual deles?", "ask", false, 0, 0, false, Mood.Calm) == Mood.Doubt && Temper.Said("Parei.", "stop", false, 0, 0, false, Mood.Calm) == Mood.Calm && Temper.Said("Feito.", "ok", false, 0, 0, false, Mood.Calm) == Mood.Better);
            string none = ""; foreach (string[] k in Senses.Kinds) if (Temper.Notice(k[0], false) == Mood.Calm && k[0] != "partida") none += " " + k[0]; Check("todo aviso tem a cara do motivo" + none, none == "" && Temper.Notice("queda", false) == Mood.Hurt && Temper.Notice("download", false) == Mood.Happy && Temper.Notice("partida", true) == Mood.Hot && Temper.Notice("bateria", false) == Mood.Tired);
            Check("perto do relógio: jogo cala tudo, pergunta aparece antes do trabalho", Temper.Tray(Mood.Focus, true, true, "Envio?", true) == Mood.Focus && Temper.Tray(Mood.Calm, true, true, "Envio?", true) == Mood.Waiting && Temper.Tray(Mood.Calm, true, false, "", false) == Mood.Thinking && Temper.Tray(Mood.Hot, false, false, "", false) == Mood.Hot); Check("bateria no fim só fora da tomada", Temper.Weary(8, false) && !Temper.Weary(8, true) && !Temper.Weary(40, false) && !Temper.Weary(-1, false));
            DateTime t = new DateTime(2026, 12, 25, 3, 0, 0); Mind n = new Mind(t); Stats s_ = new Stats(); List<Failure> clean = new List<Failure>(); Check("madrugada com alguém aqui: cansado, e depois dorme", n.Feel(s_, clean, t) == Mood.Tired && n.Feel(s_, clean, t.AddSeconds(95)) == Mood.Asleep); t = t.AddHours(9); n = new Mind(t); s_.GpuTemp = 90; s_.Margin = -3; bool hot = n.Feel(s_, clean, t) == Mood.Hot; s_.GpuTemp = 70; s_.Margin = 17; bool still = n.Feel(s_, clean, t.AddSeconds(1)) != Mood.Relieved; n.Feel(s_, clean, t.AddSeconds(2)); Check("esfriou de verdade: aliviado por um instante, e passa", hot && still && n.Feel(s_, clean, t.AddSeconds(3)) == Mood.Relieved && n.Feel(s_, clean, t.AddSeconds(12)) == Mood.Calm); n.Weary = true; Check("bateria no fim: cansado", n.Feel(s_, clean, t.AddSeconds(13)) == Mood.Tired);
        }
        /* temper] */
    }
}
