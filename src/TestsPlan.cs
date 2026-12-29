using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace BoxBox
{
    static partial class Tests
    {
        /// How the agent checks itself: what it expects from each step, the questions before it says that it finished, aiming that can miss, and telling the plan without doing it.
        static void Plan_()
        {
            Func<List<string[]>> had = Apps.Source; Func<bool> holds = Ai.Holds; Func<string, string, string, string> think = Inquiry.Think; Func<string, List<object>, Action<string>, Func<bool>, bool> stream = Runner.Stream; Apps.Source = delegate { return new List<string[]> { new string[] { "Bloco de Notas", "notepad" } }; }; Apps.Forget(); Ai.Holds = delegate { return true; }; Inquiry.Think = delegate { return "{}"; };
            try { Hopes_(); Finished_(); } finally { Apps.Source = had; Apps.Forget(); Ai.Holds = holds; Inquiry.Think = think; Runner.Stream = stream; }
        }
        static void Hopes_()
        {
            Table("o que a IA espera ver", new string[] { "espero Salvar como|Salvar como", "- espero ver: \"Tudo certo\".|Tudo certo", "esperar \"Tudo certo\"|nada", "clicar 2 \"Ok\"|nada", "espero|nada" }, delegate(string s) { return Hope.Line(s); });
            Check("o passo de esperar continua sendo um passo, e o que se espera ver não é", Step.Parse("esperar \"Tudo certo\"") != null && Step.Parse("espero Tudo certo") == null);
            Sight was = Screen_.Of("app.exe", "Loja", "botão:Pedidos", "texto:Carregando", "texto:Início"), now = Screen_.Of("app.exe", "Loja - Pedidos", "botão:Voltar", "texto:Seus pedidos de hoje", "texto:Início");
            Table("compara o que esperava com a tela seguinte", new string[] { "seus pedidos de hoje|sim", "a página Seus pedidos|sim", "Início|não sei", "Relatório de vendas|não", "pedidos do Caio|não sei", "a janela aberta|não sei", "sumir Carregando|sim", "sumir Início|não", "|não sei" }, delegate(string s) { bool? m = Hope.Met(s, was, now); return m == null ? "não sei" : m.Value ? "sim" : "não"; });
            Sight read = Screen_.Of("app.exe", "Loja", "escrito:Pedldos"); read.Read = true; Sight shut = Screen_.Of("app.exe", "Loja", "botão:x"); shut.Shut = "particular"; Check("letra lida da imagem e janela particular não provam que faltou", Hope.Met("Relatório", was, read) == null && Hope.Met("Relatório", was, shut) == null && Hope.Met("Relatório", null, now) == null); Check("o mesmo botão em outra língua não conta como falta", Hope.Met("Salvar como", was, Screen_.Of("app.exe", "Editor", "botão:Save as")) == null);
            Check("a resposta sem o campo novo continua valendo", Hope.Form("{\"acao\":\"ler\"}") == null && Hope.Form("não é json") == null && Hope.Form("{\"espera\":\"Tudo certo\"}") == "Tudo certo" && Wits.Line("{\"acao\":\"clicar\",\"alvo\":\"Pedidos\",\"numero\":1}", was) == "clicar 1 \"Pedidos\"");
            foreach (bool comes in new bool[] { false, true })
            {
                int turn = 0; string heard = ""; Screen_ h = new Screen_(); h.Now = Screen_.Of("app.exe", "Loja", "botão:Gerar", "texto:a", "texto:b", "texto:c"); if (comes) h.Next["clicar Gerar"] = Screen_.Of("app.exe", "Loja", "botão:Gerar", "texto:Resumo pronto", "texto:b", "texto:c");
                Runner.Stream = delegate(string sys, List<object> input, Action<string> line, Func<bool> stop) { if (++turn == 1) { line("espero Resumo pronto"); line("clicar \"Gerar\""); return true; } heard = Ai.Get(input[0], "text") as string; line("pronto Gerado."); return true; }; bool good; Runner r = new Runner(h, "resolve isso na página pra mim", null, new List<string>()); r.Patience = 100; r.Run(out good);
                Check(comes ? "o que esperava apareceu, e nada é avisado" : "o que esperava não apareceu, e a IA fica sabendo", good && h.Acts.Count == 1 && heard.Contains("esperava ver “Resumo pronto”") == !comes);
            }
        }
        static void Finished_()
        {
            Func<string, string, string, string, string> done = delegate(string request, string past, string screen, string answer) { Inquiry.Think = delegate { return answer; }; string says; bool? ok = Wits.Done(request, past, screen, null, out says); return (ok == null ? "?" : ok.Value ? "sim" : "não") + (ok == false ? " " + says : ""); };
            const string ask = "renomeia a nota para Feira e fixa ela no topo", named = "clicar 3 \"Renomear\"\nescrever 4 \"Nome\" | Feira"; string bare = "Janela: x.exe - Notas\n1 texto Feira\n2 botão Fixar no topo", whole = "Janela: x.exe - Notas\n1 texto Feira fixada no topo\n2 botão Desafixar"; Func<string, string, string, string> form = delegate(string proof, string step, string left) { return "{\"prova\":\"" + proof + "\",\"pediu\":\"x\",\"mostra\":\"x\",\"estado\":\"feito\"" + (step == null ? "" : ",\"passo\":" + step) + (left == null ? "" : ",\"falta\":\"" + left + "\"") + ",\"cumprido\":true}"; };
            string half = done(ask, named, bare, form("Feira", "true", "fixar no topo")); Check("uma parte do pedido ficou de fora: ainda não terminou (" + half + ")", half.StartsWith("não") && half.Contains("fixar no topo"));
            string all = named + "\nclicar 2 \"Fixar\""; Check("com as duas partes feitas, terminou", done(ask, all, whole, form("Feira fixada no topo", "true", "nada")) == "sim" && done(ask, all, whole, form("Feira fixada no topo", "true", "fixar no topo")) == "sim" && done(ask, all, whole, form("Feira fixada no topo", null, null)) == "sim");
            string idle = all + Hope.Missed("Tudo salvo"); Check("o último passo não deu em nada, e a tela diz o mesmo", done(ask, idle, whole, form("Feira fixada no topo", "false", "nada")).StartsWith("não") && done(ask, all + " => nada mudou na tela", whole, form("Feira fixada no topo", "false", "nada")).StartsWith("não")); Check("só a palavra da IA contra o que a tela mostra não segura o fim", done(ask, all, whole, form("Feira fixada no topo", "false", "nada")) == "sim");
            Check("o que só foi esperado não serve de prova", done(ask, idle, whole, form("Tudo salvo", "true", "nada")).StartsWith("não")); Check("o que quis fazer e não fez não é passo", Hope.Idle(named + " => nada mudou na tela\nquis terminar -> ainda não") && !Hope.Idle(named + "\nquis terminar -> ainda não") && !Hope.Idle("") && !Hope.Idle(null));
            List<Step> open = new List<Step> { new Step("abrir", "Bloco de Notas", null) }; Check("abrir não é o pedido inteiro quando ele pede mais", Hope.Short(open, "abre o bloco de notas e cola o texto") && !Hope.Short(open, "abre o bloco de notas") && !Hope.Short(new List<Step>(), "abre o bloco de notas e cola o texto"));
            { int turn = 0, asked = 0; Inquiry.Think = delegate { asked++; return "{}"; }; Screen_ h = new Screen_(); h.Now = Screen_.Of("app.exe", "Loja", "botão:Gerar", "texto:a", "texto:b", "texto:c"); h.Next["clicar Gerar"] = Screen_.Of("app.exe", "Loja", "texto:Resumo", "texto:a", "texto:b", "texto:c"); Runner.Stream = delegate(string sys, List<object> input, Action<string> line, Func<bool> stop) { turn++; line(turn == 1 ? "clicar \"Gerar\"" : turn == 2 ? "ler" : "pronto Gerado."); return true; }; bool good; Runner r = new Runner(h, "resolve isso na página pra mim", null, new List<string>()); r.Patience = 100; r.Run(out good); Check("olhar de novo antes de terminar não escapa da conferência", good && turn == 3 && asked > 0); }
        }
    }
}
