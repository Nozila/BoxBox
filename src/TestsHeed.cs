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
        }
    }
}
