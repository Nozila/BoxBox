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
                Ai.Use(dir); Ai.Holds = delegate { return true; }; Native.Fits = delegate { return true; }; Inquiry.Think = delegate { throw new AiError(-2); }; Yielding_(looks); Unread_();
            }
            finally { Motor.Playing = playing; Ai.Holds = had; Native.Fits = fits; Native.Ask = looks; Inquiry.Think = think; Runner.Stream = stream; Relief.Working = null; Ai.Use(Path.Combine(Path.GetTempPath(), "boxbox-nada")); Wipe(dir); }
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
