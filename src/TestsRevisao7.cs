using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// What the review after the sixth found in the agent and in the voice. Names, sites and screens are invented.
    static partial class Tests
    {
        /// A program that was opened before the sentence ended, and a sentence that never became a request.
        static void Early7_()
        {
            DateTime t = new DateTime(2026, 5, 4, 14, 0, 0); Func<double, string, int> closes = delegate(double ago, string final) { return Ahead.Astray(new List<KeyValuePair<string, DateTime>> { new KeyValuePair<string, DateTime>("Word", t.AddSeconds(-ago)) }, final, t).Count; };
            Check("a frase mudou de ideia: o que abriu antes do fim se fecha", closes(3, "abre o Excel") == 1 && closes(3, "") == 1 && closes(3, "abre o Word e escreve oi") == 0); Check("o que abriu em uma frase antiga não é fechado pelo próximo pedido", closes(31, "que horas são") == 0 && closes(3000, "abre o Excel") == 0 && closes(-60, "abre o Excel") == 0);
            Listener l = new Listener(); Wake w = new Wake("Marvin", null); Diary d = new Diary(); l.Hear("marvin me lembra de", t, d, w); bool half = l.Halfway; l.Hear("comprar leite", t.AddSeconds(1), d, w); Check("sabe quando o pedido ainda espera o fim", half && !l.Halfway);
        }
        /// The word "pesquisa" in the name of a field that is not a search.
        static void Survey7_()
        {
            Func<string, string[], string> acts = delegate(string field, string[] others) { List<string> l = new List<string> { "campo:Barra de endereço e de pesquisa", "campo:" + field, "texto:a", "texto:b", "texto:c" }; l.AddRange(others); Screen_ h = new Screen_(); h.Now = Screen_.Of("chrome.exe", "Horta", l.ToArray()); return string.Join(";", Turns(h, "resolve isso nessa página", new string[] { "escrever 2 \"" + field + "\" | muito boa", "desisto Parei." }, null, null).ToArray()); }; Func<string, string> wrote = delegate(string f) { return "escrever " + f + "=muito boa"; };
            string one = "Pesquisa de satisfação", two = "Pesquisar na horta"; string a = acts(one, new string[] { "campo:Nome", "botão:Enviar" }), b = acts(one, new string[] { "botão:Enviar" }), c = acts(two, new string[] { "campo:E-mail", "botão:Salvar" }); Check("formulário com botão de enviar ou salvar não leva Enter sozinho: " + a + " / " + b + " / " + c, a == wrote(one) && b == wrote(one) && c == wrote(two));
            Check("busca de verdade continua sendo confirmada, também com a barra do navegador na tela", acts(two, new string[] { "botão:Fechar" }) == wrote(two) + ";tecla enter" && acts(two, new string[] { "campo:Cidade" }) == wrote(two) + ";tecla enter" && acts(two, new string[] { "botão:Enviar" }) == wrote(two) + ";tecla enter");
        }
        /// Turning parts of the method off is only to compare.
        static void Off7_() { Check("partes do método só se desligam no programa aberto para teste", Method.Without(new string[] { "BoxBox.exe", "--test", "x.txt" }, "cego,espero") == "cego,espero" && Method.Without(new string[] { "BoxBox.exe", "--test", "x.txt" }, null) == "" && Method.Without(new string[] { "BoxBox.exe" }, "metodo") == "" && Method.Without(new string[] { "BoxBox.exe", "--agente", "--test" }, "metodo") == "" && Method.Without(null, "metodo") == ""); }
        /// A part of the request that was already as it was asked.
        static void Already7_()
        {
            string ask = "coloca Horta no título e liga o modo noturno", left = "liga o modo noturno"; Func<string, bool> was = delegate(string said) { return Shares_.Was(ask, left, said); };
            Check("“já estava ligado” conta como resposta para a parte que ninguém tocou", was("pronto Mudei o título, e o modo noturno já estava ligado.") && was("pronto Troquei o título. O resto já estava assim.") && was("pronto Title changed; night mode was already on.")); Check("mas não quando fala de outra parte, nem quando não fala nada", !was("pronto O título já estava certo.") && !was("pronto Feito.") && !was("pronto Mudei o título.") && !was(null));
            Func<string, string> told = delegate(string end) { List<string> heard = new List<string>(); Screen_ h = new Screen_(); h.Now = Screen_.Of("app.exe", "Editor", "campo:Título", "botão:Fechar", "texto:a", "texto:b"); Turns(h, ask, new string[] { "escrever 1 \"Título\" | Horta", end, "desisto Parei." }, heard, null); return string.Join("\n", heard.ToArray()); }; const string push = "fala desta parte do pedido"; Check("quem diz que já estava não é empurrado a mexer, e quem só diz pronto ainda ouve", !told("pronto Mudei o título, e o modo noturno já estava ligado.").Contains(push) && told("pronto Mudei o título.").Contains(push));
        }
        /// The enter that confirms an address, and the one that confirms something else.
        static void Later7_()
        {
            Func<string, string> acts = delegate(string lines) { Screen_ h = new Screen_(); h.Now = Screen_.Of("chrome.exe", "Notícias", "campo:Barra de endereço e de pesquisa", "campo:Recado", "texto:b", "texto:c"); return string.Join(";", Turns(h, "resolve isso na página pra mim", new string[] { lines, "desisto Parei." }, null, null).ToArray()); }; string bar = "escrever 1 \"Barra de endereço e de pesquisa\" | exemplo.com/horta\n", open = "abrir https://exemplo.com/horta";
            string near = acts(bar + "motivo confirmar\ntecla enter"), far = acts(bar + "escrever 2 \"Recado\" | oi\ntecla enter"); Check("o Enter logo depois do endereço sobra; o que vem depois de outro campo vale: " + near + " / " + far, near == open && far == open + ";escrever Recado=oi;tecla enter");
        }
        /// The step worked, and what it caused was a question inside the page.
        static void Asked7_()
        {
            Func<string[], Sight> of = delegate(string[] more) { List<string> l = new List<string> { "caixa:Aviso sonoro", "campo:Apelido", "texto:10:01" }; l.AddRange(more); Sight s = Screen_.Of("chrome.exe", "Ajustes", l.ToArray()); s.Spots[0].Mark = "desmarcada"; s.Spots[1].Value = ""; return s; }; Sight a = of(new string[0]), asks = of(new string[] { "texto:Ligar mesmo assim?", "botão:Sim", "botão:Não" }), ad = of(new string[] { "botão:Comprar meias" }); Step click = new Step("clicar", "Aviso sonoro", null), write = new Step("escrever", "Apelido", "Lua Torta");
            Check("abriu pergunta na própria página: o clique valeu, e falta responder", Effect_.Failed(click, a, asks) == null && Effect_.Failed(write, a, asks) == null); Check("um anúncio que apareceu, ou uma pergunta que já estava lá, não é sinal de que valeu", Effect_.Failed(click, a, ad) != null && Effect_.Failed(click, asks, asks) != null);
        }
        /// The cursor was put in the bar by a key or by a click, and what is typed names no field.
        static void Aimed7_()
        {
            Sight w = Screen_.Of("chrome.exe", "Horta", "campo:Barra de endereço e de pesquisa", "campo:Recado", "texto:b", "texto:c"), bare = Screen_.Of("chrome.exe", "Horta", "campo:Recado"), pad = Screen_.Of("notepad.exe", "Horta", "campo:Texto"); Step key = new Step("tecla", "ctrl+l", null), click = new Step("clicar", w.Spots[0].Name, null), all = new Step("tecla", "ctrl+a", null), piece = new Step("escrever", "", "bolo");
            Func<string, Sight, Step[], string> judge = delegate(string text, Sight on, Step[] done) { string why; Step s = new Step("escrever", "", text); return Guard.Judge(s, Direct.Aimed(s, null, on, new List<Step>(done)), on, "usa a barra de endereço", "", new List<string> { "lojalua" }, out why).ToString(); };
            foreach (string s in new string[] { "nubank.com.br", "https://lojalua.com.br/a", "exemplo.com/jogo.exe", "nubank.com.br\\n" }) Check("com o cursor na barra, banco e site proibido não passam: " + s, judge(s, w, new Step[] { key }) == "No" && judge(s, bare, new Step[] { key }) == "No" && judge(s, w, new Step[] { click }) == "No" && judge(s, w, new Step[] { key, all }) == "No" && judge(s, w, new Step[] { key, piece }) == "No" && judge(s, w, new Step[] { new Step("tecla", "ctrl+t", null) }) == "No");
            Check("busca e endereço comum seguem, e texto fora da barra também", judge("bolo de milho", w, new Step[] { key }) == "Go" && judge("exemplo.com/horta", w, new Step[] { key }) == "Go" && judge("nubank.com.br", w, new Step[] { key, new Step("clicar", "Recado", null) }) == "Go" && judge("nubank.com.br", w, new Step[0]) == "Go" && judge("nubank.com.br", pad, new Step[] { key }) == "Go");
            Screen_ h = new Screen_(); h.Now = w; string acts = string.Join(";", Turns(h, "usa a barra de endereço para resolver isso", new string[] { "tecla ctrl+l\nescrever - | nubank.com.br\ntecla enter" }, null, null).ToArray()); Check("e no meio de uma tarefa nada é escrito: " + acts, acts == "tecla ctrl+l");
        }
        /// With hiss, what is left of the name sounds like "vó": what was asked for tells who was called.
        static void Granny7_()
        {
            Func<List<string[]>> had = Apps.Source; Apps.Source = delegate { return new List<string[]> { new string[] { "Krita", "a" }, new string[] { "Calculadora", "b" } }; }; Apps.Forget(); try
            {
                Wake w = new Wake("Box Box", null); Table("com chiado, pedido feito à avó não acorda, e o que é do computador acorda", new string[] { "vó, abre a porta|nada", "Vó abre a janela|nada", "vovó, fecha o portão da garagem|nada", "vó, abre a geladeira e pega o leite|nada", "Vovó vai abrir a janela|nada", "Vovó vai abrir o arquivo|nada", "vó, faz arroz com feijão|nada", "vó, organiza o armário|nada", "vó, abre o arquivo da escola|abre o arquivo da escola", "vó, vó, fecha a aba|fecha a aba", "vó abre o Krita|abre o Krita", "Vó, voz, pesquisa bolo de milho|pesquisa bolo de milho", "vovó, abre o youtube|abre o youtube", "Voz abre a calculadora|abre a calculadora", "vó, que horas são|que horas são" }, delegate(string s) { return w.Match(s, true); });
                Check("com o nome inteiro, quem decide é o pedido, como antes", w.Match("Box Box, abre a porta", true) == "abre a porta");
            }
            finally { Apps.Source = had; Apps.Forget(); }
        }
        /// The program was named, and the sentence says that it is for another time.
        static void When7_()
        {
            Func<List<string[]>> had = Apps.Source; string near = Reflex.Near; Apps.Source = delegate { return new List<string[]> { new string[] { "Krita", "a" }, new string[] { "Steam", "b" } }; }; Apps.Forget(); Reflex.Near = null; try
            {
                Func<string, string> opens = delegate(string said) { return new Ahead().Hear(said, true).Count > 0 ? "abre" : "espera"; };
                Table("hora marcada não abre o programa antes", new string[] { "abre o Krita às 20h|espera", "abre o Krita às 8h30|espera", "abre o Krita às 20:15|espera", "abre o Krita às vinte|espera", "abre o Krita em dez minutos|espera", "abre o Krita em meia hora|espera", "abre o Krita em uma hora e meia|espera", "abre o Krita em vinte e cinco minutos|espera", "abre o Krita daqui a pouco|espera", "abre o Krita mais tarde|espera", "mais tarde abre o Krita|espera", "abre o Krita de noite|espera", "abre o Krita hoje à noite|espera", "abre o Krita na sexta-feira|espera", "abre o Krita à meia-noite|espera", "abre o Krita|abre", "abre o Krita agora|abre" }, opens);
                Check("e o que já abriu não fica, quando a hora vem no fim", !Ahead.Wanted("Krita", "abre o Krita às 20h") && !Ahead.Wanted("Krita", "abre o Krita mais tarde") && Ahead.Wanted("Krita", "abre o Krita e desenha uma noite de lua") && Ahead.Wanted("Krita", "abre o Krita e a segunda foto"));
            }
            finally { Apps.Source = had; Apps.Forget(); Reflex.Near = near; }
        }
        /// The large reading takes 700 MB, and a game that opens needs them at once.
        static void Game7_()
        {
            Func<string, ILight> small = Hearer.Small; Func<string, bool> sharp = Hearer.Sharp; Hearer.Small = delegate { return new Little_(); }; Hearer.Sharp = delegate { return false; }; try
            {
                bool playing = false; using (Hearer h = new Hearer("pt")) { h.Light = delegate { return playing; }; Again.Pretend(); for (int i = 0; i < 20; i++) h.Feed(new short[Hearer.Slice]); bool kept = Again.Held; playing = true; for (int i = 0; i < 10; i++) h.Feed(new short[Hearer.Slice]); Check("a leitura pesada sai da memória em um segundo quando um jogo abre, e fica quando não há jogo", kept && !Again.Held); }
            }
            finally { Again.Tidy(true); Hearer.Small = small; Hearer.Sharp = sharp; }
        }
        /// The name of who gets a message is in no list of this computer.
        static void Name7_()
        {
            Func<List<string[]>> had = Apps.Source; Apps.Source = delegate { return new List<string[]> { new string[] { "Krita", "a" } }; }; Apps.Forget(); try
            {
                Table("o desempate não troca o nome de quem recebe", new string[] { "manda oi para a Marina;Manda oi para a Malina.;manda oi para a marina|Manda oi para a Malina.", "avisa a Marina que cheguei;Avisa a Malina que cheguei;avisa a marina que cheguei|Avisa a Malina que cheguei", "liga pro Carlo;Liga pro Karlos;liga pro carlo|Liga pro Karlos", "pesquisa uma gaveta de madeira;Pesquisa uma caveta de madeira.;pesquisa uma gaveta de madeira|Pesquisa uma gaveta de madeira." }, delegate(string s) { string[] p = s.Split(';'); return Doubt.Vote(p[0], p[1], p[2]); });
                string[] often = { "manda oi para a Marina", "manda recado para a Marina", "manda foto para a Marina" }; Check("nem o costume, nem o que está escrito aqui, nem a IA", Doubt.Habit("manda oi para a Malina", often) == "manda oi para a Malina" && Doubt.Fits("manda oi para a Malina", "manda oi para a Marina", often) == "manda oi para a Malina" && !Doubt.Close("manda oi para a Malina", "manda oi para a Marina"));
                Table("onde vai o nome de alguém", new string[] { "manda oi para a|sim", "envia a foto pra minha|sim", "chama o|sim", "avisa|sim", "manda a foto para a Ana|sim", "procura a foto do|não", "abre o|não", "toca a trilha do|não" }, delegate(string s) { string[] w = (s + " x").Split(' '); return Doubt.Person(w, w.Length - 1) ? "sim" : "não"; });
            }
            finally { Apps.Source = had; Apps.Forget(); }
        }
        /// The AI gives up for a moment, and the last step is not judged again against the screen that it already made.
        static void Twice7_()
        {
            Func<string, Sight> of = delegate(string mark) { Sight s = Screen_.Of("app.exe", "Ajustes", "caixa:Aviso sonoro", "botão:Cor", "texto:a", "texto:b"); s.Spots[0].Mark = mark; return s; }; List<string> heard = new List<string>(); Screen_ h = new Screen_(); h.Now = of("desmarcada"); h.Next["clicar Aviso sonoro"] = of("marcada"); Turns(h, "cuida dos avisos nesses ajustes", new string[] { "clicar 1 \"Aviso sonoro\"", "desisto Parei." }, heard, null); Check("a caixa que virou não passa a “não valeu” depois de uma desistência (" + heard.Count + ")", heard.Count > 2 && !string.Join("\n", heard.ToArray()).Contains("não valeu"));
            h = new Screen_(); h.Now = of("desmarcada"); List<string> acts = Turns(h, "arruma isso nesse editor pra mim", new string[] { "clicar 2 \"Cor\"", "desisto Parei.", "clicar 2 \"Cor\"", "desisto Parei." }, null, null); int n = acts.FindAll(delegate(string a) { return a == "clicar Cor"; }).Count; Check("uma tentativa conta uma vez só, e a segunda ainda pode ser feita (" + n + ")", n == 2);
        }
        /// Music in the room sounds like somebody speaking, and never writes a word.
        static void Waits7_()
        {
            DateTime t = new DateTime(2026, 5, 4, 14, 0, 0); Diary d = new Diary(); Wake w = new Wake("Marvin", null); Func<Listener, double, double, double> until = delegate(Listener l, double from, double to) { for (double s = from; s < to; s += .1) { l.Hold(t.AddSeconds(s)); if (l.Tick(t.AddSeconds(s)) != null) return s; } return -1; };
            Listener a = new Listener(); a.Hear("marvin me lembra de", t, d, w); double sent = until(a, .1, 60); Check("frase deixada no meio, com música tocando, não espera para sempre (" + sent.ToString("0.0") + " s)", sent > 25 && sent < 33 && !a.Halfway);
            Listener b = new Listener(); b.Hear("marvin", t, d, w); until(b, .1, 25); bool still = b.Awake(t.AddSeconds(25)); until(b, 25, 60); Check("chamada sem pedido também acaba, mas não no meio de uma frase longa", still && !b.Awake(t.AddSeconds(60)));
            Listener c = new Listener(); c.Hear("marvin me lembra de", t, d, w); until(c, .1, 20); Hint whole = c.Hear("comprar leite", t.AddSeconds(20), d, w); Check("quem fala por muito tempo ainda completa o pedido", whole != null && whole.Text == "me lembra de comprar leite"); b.Call(t.AddSeconds(100), 8); until(b, 100.1, 120); Check("e a próxima chamada tem o tempo inteiro de novo", b.Awake(t.AddSeconds(120)));
        }
        /// A video that is longer than the limit says what was left out.
        static void Cut7_()
        {
            int most = Film.Longest; string f = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "boxbox-teste-" + Guid.NewGuid() + ".mp4"); try { Film.Longest = 2; Film.Make(Deck.Parse("# Um\n## Dois\nx\n## Três\ny"), f, null, null, null); string cut = Film.Lacks(), again = Film.Lacks(); System.IO.File.Delete(f); Film.Longest = most; Film.Make(Deck.Parse("# Um"), f, null, null, null); Check("vídeo que passou do limite conta quantos slides ficaram de fora:" + cut, cut.Contains(": 2.") && again == "" && Film.Lacks() == ""); } finally { Film.Longest = most; try { System.IO.File.Delete(f); } catch (System.IO.IOException) { } }
        }
        /// The recogniser of voice is there and does not open.
        static void Pieces7_()
        {
            Func<short[], string> hear = Own.Hear; Func<long> room = Own.Room; try { Own.Room = delegate { return -1; }; Own.Hear = delegate { throw new EntryPointNotFoundException("x"); }; Check("reconhecedor com defeito vira aviso, e não fecha o programa ao gravar a própria voz", (Own.Keep(Talk_(Own.Hertz, 8, 5000, 20), "a", new string[] { "a" }, true) ?? "").StartsWith("O reconhecimento de voz não abriu")); } finally { Own.Hear = hear; Own.Room = room; }
        }
    }
}
