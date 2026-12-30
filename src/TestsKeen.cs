using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace BoxBox
{
    /// What the agent proves by itself before it asks anybody, what it says when nobody could check, and what it does when a game opens. Sentences and screens are invented: the rules have to work for any.
    static partial class Tests
    {
        static void Keen_()
        {
            string dir = Path.Combine(Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid()); Directory.CreateDirectory(dir); Func<bool> playing = Motor.Playing, had = Ai.Holds, fits = Native.Fits; Func<List<object>, string> looks = Native.Ask; Func<string, string, string, string> think = Inquiry.Think; Func<string, List<object>, Action<string>, Func<bool>, bool> stream = Runner.Stream; try
            {
                Ai.Use(dir); Ai.Holds = delegate { return true; }; Native.Fits = delegate { return true; }; Inquiry.Think = delegate { throw new AiError(-2); }; Yielding_(looks); Unread_(); Told_(); Unsure_();
            }
            finally { Motor.Playing = playing; Ai.Holds = had; Native.Fits = fits; Native.Ask = looks; Inquiry.Think = think; Runner.Stream = stream; Relief.Working = null; Ai.Use(Path.Combine(Path.GetTempPath(), "boxbox-nada")); Wipe(dir); }
        }
        /// Nobody could check it and nothing was done: it never says that it is done.
        static void Unsure_()
        {
            Check("o que já estava como a pessoa quer vale sem nenhum passo", Wits.Already("liga a névoa da varanda", "Janela: x.exe - Casa\n1 caixa Névoa da varanda [marcada]\n2 caixa Rega [desmarcada]") == "Névoa da varanda" && Wits.Already("liga a névoa da varanda", "Janela: x.exe - Casa\n1 caixa Névoa da varanda [desmarcada]") == null && Wits.Already("vê se a estufa tá fechada, se não tiver fecha", "Janela: x.exe - Casa\n1 texto Estufa fechada") == "Estufa fechada" && Wits.Already("vê se a estufa tá fechada, se não tiver fecha", "Janela: x.exe - Casa\n1 texto Estufa aberta") == null && Wits.Already("rega a horta", "Janela: x.exe - Casa\n1 texto Horta regada") == null);
            Thinker.Edit(delegate(Thinker t) { t.Line(new List<Place> { new Place(Motor.Id, "mage-4b") }); }); Motor.Playing = delegate { return false; }; int looks = 0; Native.Ask = delegate { looks++; return "Action: Done.\n<tool_call>{\"name\": \"computer_use\", \"arguments\": {\"action\": \"terminate\", \"status\": \"success\"}}</tool_call>"; };
            Screen_ h = new Screen_(); h.Now = Screen_.Of("app.exe", "Loja", "botão:Outro", "texto:a", "texto:b", "texto:c"); bool good; Runner r = new Runner(h, "resolve isso na página pra mim", null, new List<string>()); r.Patience = 100; string end = r.Run(out good); Check("a IA que olha diz pronto sem ter feito nada: ouve isso uma vez, e depois ele conta que não confirmou (" + looks + ", " + end + ")", !good && looks == 2 && h.Acts.Count == 0 && end.StartsWith(Lang.T("Não consegui confirmar na tela que ficou pronto: ")));
        }
        /// What was asked is written on the screen in the verb of the request: that ends it, without one more look.
        static void Told_()
        {
            string list = "Janela: x.exe - Matrículas\n1 item Marina, turma 3, esperando\n2 item Leo, turma 1, esperando", past = "clicar 1 \"Marina, turma 3, esperando\"\nclicar 2 \"Aprovar\"", now = "Janela: x.exe - Matrícula da Marina\n1 texto Aprovada\n2 botão Voltar";
            Check("a tela diz no particípio o que foi pedido, e isso basta", Wits.Told("aprova a matrícula que a Marina pediu", past, list, now) == "Aprovada" && Wits.Told("pede pra embrulharem o vaso", "clicar 1 \"Embrulhar\"", "Janela: x.exe - Cesta\n1 botão Embrulhar", "Janela: x.exe - Cesta\n1 texto Vaso embrulhado\n2 botão Desfazer") == "Vaso embrulhado" && Wits.Told("aceita todas as sugestões", "clicar 2 \"Aceitar todas\"", "Janela: x.exe - Texto\n1 botão Aceitar esta\n2 botão Aceitar todas", "Janela: x.exe - Texto\n1 texto Todas as sugestões aceitas") == "Todas as sugestões aceitas");
            Check("de outra pessoa, negado, ainda por clicar ou que já estava lá não basta", Wits.Told("aprova a matrícula que o Leo pediu", past, list, now) == null && Wits.Told("aprova a matrícula que a Marina pediu", past, list, now.Replace("Aprovada", "Ainda não aprovada")) == null && Wits.Told("aprova a matrícula que a Marina pediu", past, list, now + "\n3 botão Aprovar") == null && Wits.Told("aprova a matrícula que a Marina pediu", past, list + "\n3 texto Aprovada", now) == null && Wits.Told("aprova a matrícula que a Marina pediu", past + " -> falhou: sumiu", list, now) == null);
            Check("a palavra que falta na tela, o nome que parece particípio e uma só no lugar de todas também não", Wits.Told("apaga a foto que tá tremida", "clicar 1 \"Apagar\"", "Janela: x.exe - Fotos\n1 botão Apagar", "Janela: x.exe - Fotos\n1 texto Foto apagada") == null && Wits.Told("pede duas marmitas", "clicar 1 \"Pedir\"", "Janela: x.exe - Marmitas\n1 botão Pedir", "Janela: x.exe - Marmitas\n1 texto Pedido mínimo: 30") == null && Wits.Told("aceita todas as sugestões", "clicar 1 \"Aceitar esta\"", "Janela: x.exe - Texto\n1 botão Aceitar esta", "Janela: x.exe - Texto\n1 texto Sugestão aceita") == null);
            string home = "Janela: x.exe - Conta\n1 botão Avisos", mark = "clicar 1 \"Avisos\"\nclicar 2 \"Receber o resumo por carta\" => “Receber o resumo por carta” agora está marcada\n", ask = "quero receber o resumo por carta"; Check("a opção marcada e salva é o resultado, se nada deu errado", Wits.Saved(ask, mark + "clicar 4 \"Salvar\"", home, home) == "Receber o resumo por carta" && Wits.Saved(ask, mark + "clicar 4 \"Voltar\"", home, home) == null && Wits.Saved(ask, mark + "clicar 4 \"Salvar\"", home, home + "\n2 texto Não foi possível salvar") == null && Wits.Saved(ask, mark + "clicar 4 \"Salvar\"", home, home + "\n2 botão Salvar") == null && Wits.Saved("quero receber o boleto por carta", mark + "clicar 4 \"Salvar\"", home, home) == null);
            bool looking = Native.Now; try { Native.Now = true; string says; Check("quem trabalha olhando também termina aqui, sem olhar mais uma vez", Wits.Done("aprova a matrícula que a Marina pediu", past, now, null, list, out says) == true && says == "Aprovada"); } finally { Native.Now = looking; }
            int calls = 0; Screen_ h = new Screen_(); h.Now = Screen_.Of("x.exe", "Matrículas", "item:Marina, turma 3, esperando", "texto:a", "texto:b", "texto:c"); h.Next["clicar Marina, turma 3, esperando"] = Screen_.Of("x.exe", "Matrícula da Marina", "botão:Aprovar", "texto:a", "texto:b", "texto:c"); h.Next["clicar Aprovar"] = Screen_.Of("x.exe", "Matrícula da Marina", "texto:Aprovada", "texto:a", "texto:b", "texto:c"); Runner.Stream = delegate(string sys, List<object> input, Action<string> line, Func<bool> stop) { calls++; line(calls == 1 ? "clicar \"Marina, turma 3, esperando\"" : "clicar \"Aprovar\""); return true; }; Native.Fits = delegate { return false; }; bool good; Runner r = new Runner(h, "aprova a matrícula que a Marina pediu", null, new List<string>()); r.Ask = delegate { return true; }; r.Patience = 100; string end = r.Run(out good); Check("com a IA grande, a prova da tela encerra sem mais uma pergunta (" + calls + ", " + end + ")", good && calls == 2 && end == "Aprovada."); Native.Fits = delegate { return true; };
        }
        /// Sites were found and none let itself be read: it is said as it was, and not as "I read 0 sites".
        static void Unread_()
        {
            Func<string, string> bring = Inquiry.Bring; try { Inquiry.Bring = delegate { return null; }; bool good; string say = Inquiry.Run("procura na internet oficinas de violão e me manda", delegate { return new List<Inquiry.Find> { new Inquiry.Find { Title = "Oficina", Url = "https://violao.example/a" } }; }, delegate { }, delegate { }, out good); Check("nenhum site deixou ler: diz isso, e não que leu zero: " + say, !good && say == Lang.T("Achei sites, mas nenhum me deixou ler a página. A busca ficou aberta no navegador.")); } finally { Inquiry.Bring = bring; }
        }
        /// A game opens while the AI of this computer works by looking: it leaves the card, and whoever is next goes on from there.
        static void Yielding_(Func<List<object>, string> real)
        {
            Action<bool> line = delegate(bool two) { Thinker.Edit(delegate(Thinker t) { List<Place> l = new List<Place> { new Place(Motor.Id, "mage-4b") }; if (two) l.Add(new Place("ollama", "reserva")); t.Line(l); }); }; bool game = false, good; Motor.Playing = delegate { return game; }; string press = "Action: Click “Gerar”.\n<tool_call>{\"name\": \"computer_use\", \"arguments\": {\"action\": \"click\", \"coordinate\": [10, 10]}}</tool_call>";
            Func<Screen_> shop = delegate { Screen_ h = new Screen_(); h.Now = Screen_.Of("app.exe", "Loja", "botão:Gerar", "texto:a", "texto:b", "texto:c"); h.Next["clicar Gerar"] = Screen_.Of("app.exe", "Loja", "botão:Imprimir", "texto:Resumo", "texto:b", "texto:c"); return h; }; int next = 0, own = 0; Runner.Stream = delegate(string sys, List<object> input, Action<string> say, Func<bool> stop) { next++; say("pronto Gerado."); return true; };
            line(true); Native.Ask = delegate { own++; game = true; return press; }; Screen_ s = shop(); Runner r = new Runner(s, "resolve isso na página pra mim", null, new List<string>()); r.Patience = 100; string end = r.Run(out good); Check("jogo aberto no meio da tarefa: quem é o próximo da fila continua de onde parou (" + own + ", " + next + ", " + end + ")", good && own == 1 && next == 1 && s.Acts.Count == 1);
            game = false; next = 0; s = shop(); Native.Ask = delegate { game = true; Thread.Sleep(6000); return press; }; r = new Runner(s, "resolve isso na página pra mim", null, new List<string>()); r.Patience = 100; Stopwatch w = Stopwatch.StartNew(); r.Run(out good); Check("jogo aberto enquanto a IA olhava a tela: ela larga na hora, sem esperar a resposta (" + w.ElapsedMilliseconds + " ms)", next == 1 && s.Acts.Count == 0 && w.ElapsedMilliseconds < 5000);
            line(false); Native.Ask = real; next = 0; s = shop(); r = new Runner(s, "resolve isso na página pra mim", null, new List<string>()); r.Patience = 100; end = r.Run(out good); Check("sem ninguém na fila, para e diz que espera o jogo fechar: " + end, !good && next == 0 && s.Acts.Count == 0 && end == new AiError(-7) { Who = Motor.Id }.Say); game = false;
        }
    }
}
