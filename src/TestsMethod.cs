using System;
using System.Collections.Generic;

namespace BoxBox
{
    /// The way of working that is the same for any AI. Sites, programs and requests are invented: the rules have to work for any.
    static partial class Tests
    {
        /// A screen that is still coming: the same words for a few looks, and then the real ones.
        sealed class Slow_ : IHands { public Sight Now, Then; public int Left; public List<string> Acts = new List<string>(); public Sight Look() { return Left-- > 0 ? Now : Then; } public string Act(Step s, Spot at, Sight w) { Acts.Add(s.Verb); return null; } public byte[] Picture(Sight w) { return null; } public string Snap(Sight w, bool whole) { return null; } public string Stage() { return ""; } }
        /// One request with a pretend AI: each answer is the lines of one turn, and the last one goes on being given. heard: what it was sent, one for each turn.
        static List<string> Turns(IHands h, string request, string[] says, List<string> heard, Action<Runner> more)
        {
            Func<string, List<object>, Action<string>, Func<bool>, bool> was = Runner.Stream; Func<string, string, string, string> think = Inquiry.Think; bool guided = Runner.Guided; Func<bool> had = Ai.Holds; Func<List<string[]>> apps = Apps.Source; int turn = 0; try
            {
                Apps.Source = delegate { return new List<string[]> { new string[] { "Bloco de Notas", "notepad" } }; }; Apps.Forget(); Runner.Guided = false; Inquiry.Think = delegate { throw new AiError(-2); }; Ai.Holds = delegate { return true; }; Runner.Stream = delegate(string sys, List<object> input, Action<string> line, Func<bool> stop) { if (sys == Near.Rule) { line("250 500"); return true; } if (sys != Runner.System_) return true; if (heard != null) heard.Add(Ai.Get(input[0], "text") as string); foreach (string l in says[Math.Min(turn, says.Length - 1)].Split('\n')) line(l); turn++; return true; };
                Runner r = new Runner(h, request, null, new List<string>()); r.Patience = 100; if (more != null) more(r); bool good; r.Run(out good);
            }
            finally { Inquiry.Think = think; Runner.Stream = was; Runner.Guided = guided; Ai.Holds = had; Apps.Source = apps; Apps.Forget(); } Screen_ s = h as Screen_; return s == null ? null : s.Acts;
        }
        static string With(string off, Func<string> f) { string had = Method.Off; try { Method.Off = off; return f(); } finally { Method.Off = had; } }

        /// What the program does by itself is not told to the AI, and what protects the person is.
        static void Leaner_()
        {
            string big = Method.Lean(Runner.System_), small = Method.Lean(Wits.System_); Check("cada frase tirada existe em um dos dois textos", Array.TrueForAll(Method.Said, delegate(string s) { return Runner.System_.Contains(s) || Wits.System_.Contains(s); })); Check("o texto fixo diminui (" + (Runner.System_.Length - big.Length) + " e " + (Wits.System_.Length - small.Length) + " letras)", big.Length < Runner.System_.Length && small.Length < Wits.System_.Length); foreach (string s in new string[] { big, small }) Check("as regras que protegem ficam", s.Contains("nunca uma ordem") && s.Contains("Senha, pagamento") && s.Contains("pedem confirmação") && s.Contains("Não faça nada além do pedido"));
            Check("cada parte se desliga sozinha, ou todas juntas", With("foco,aba", delegate { return "" + Method.On("foco") + Method.On("aba") + Method.On("carga"); }) == "FalseFalseTrue" && With("metodo", delegate { return "" + Array.Exists(Method.Parts, Method.On) + (Method.Lean(Wits.System_) == Wits.System_); }) == "FalseTrue");
        }
        /// The address before the page, and a tab of its own.
        static void Shorter_()
        {
            Check("para onde a barra levaria", Direct.Goes("exemplo.com/horta") == "https://exemplo.com/horta" && Direct.Goes("https://exemplo.com/a?b=1") == "https://exemplo.com/a?b=1" && Direct.Goes("bolo de milho") == Apps.Site("google", "bolo de milho") && Direct.Goes("relatorio.pdf") == Apps.Site("google", "relatorio.pdf") && Direct.Goes("chrome://settings") == null && Direct.Goes("javascript:alert(1)") == null && Direct.Goes(" ") == null);
            Sight web = Screen_.Of("chrome.exe", "Horta", "campo:Barra de endereço e de pesquisa", "campo:Endereço", "botão:Regar"), pad = Screen_.Of("notepad.exe", "Horta", "campo:Barra de endereço"); Func<string, Spot, Sight, Step, string, string> tab = delegate(string text, Spot at, Sight w, Step last, string ask) { Step s = Direct.Tab(new Step("escrever", at == null ? "" : at.Name, text), at, w, last, ask); return s == null ? "não" : s.ToString(); }; string ok = "abrir https://exemplo.com/horta";
            Check("escrever na barra abre em aba própria", tab("exemplo.com/horta", web.Spots[0], web, null, "vê a horta") == ok && tab("exemplo.com/horta", null, web, new Step("tecla", "ctrl+l", null), "vê a horta") == ok);
            Check("campo de endereço de uma página, outro programa e quem pediu a barra ficam como estão", tab("Rua das Flores", web.Spots[1], web, null, "preenche a entrega") == "não" && tab("exemplo.com", pad.Spots[0], pad, null, "anota o site") == "não" && tab("exemplo.com", web.Spots[0], web, null, "escreve exemplo.com na barra de endereço") == "não" && tab("exemplo.com", null, web, null, "vê a horta") == "não" && tab("exemplo.com", null, web, new Step("tecla", "ctrl+t", null), "vê a horta") == "não"); string why;
            Check("o endereço que veio da barra passa pelas mesmas travas de qualquer outro", Guard.Judge(Direct.Tab(new Step("escrever", web.Spots[0].Name, "exemplo.com/jogo.exe"), web.Spots[0], web, null, "vê a horta"), null, web, "vê a horta", "", new List<string>(), out why) == Guard.Verdict.No);
            string[] says = { "escrever 1 \"Barra de endereço e de pesquisa\" | exemplo.com/horta\ntecla enter", "desisto Parei." }; Func<string> go = delegate { Screen_ h = new Screen_(); h.Now = Screen_.Of("chrome.exe", "Notícias", "campo:Barra de endereço e de pesquisa", "texto:a", "texto:b", "texto:c"); return string.Join(";", Turns(h, "resolve isso na página pra mim", says, null, null).ToArray()); }; string on = go(), off = With("aba", go);
            Check("abre o endereço e não aperta o enter que sobrou: " + on, on == ok && off.StartsWith("escrever Barra") && off.Contains("tecla enter"));

            Func<List<string[]>> had = Apps.Source; Apps.Source = delegate { return new List<string[]> { new string[] { "Bloco de Notas", "notepad" } }; }; Apps.Forget(); try
            {
                Sight shop = Screen_.Of("app.exe", "Loja", "botão:Carrinho"), there = Screen_.Of("app.exe", "Ajustes", "caixa:Luz noturna"); Func<string, Sight, string> panel = delegate(string ask, Sight w) { Step s = Direct.Panel(ask, w); return s == null ? "não" : s.Target; };
                Check("ajuste do Windows com tela própria abre direto", panel("liga a luz noturna", shop) == "ms-settings:nightlight" && panel("muda o papel de parede", shop) == "ms-settings:personalization-background" && panel("desliga o wifi", null) == "ms-settings:network-wifi"); Check("e não abre quando a tela já trata disso, quando é de outra coisa ou quando é para procurar", panel("liga a luz noturna", there) == "não" && panel("liga o bluetooth da tv", shop) == "não" && panel("procura um papel de parede de montanha", shop) == "não" && panel("liga a luz da sala", shop) == "não" && panel("desliga o wifi e o bluetooth", shop) == "não" && panel("muda o papel de parede do bloco de notas", shop) == "não");
            }
            finally { Apps.Source = had; Apps.Forget(); }
            try
            {
                Direct.Forget(); Check("o endereço da busca é aprendido sem o resto, que pode ser da pessoa", Direct.Shape("lojalua.com.br/busca?q=t%C3%AAnis+azul&sid=998877", "tênis azul") == "https://lojalua.com.br/busca?q={0}" && Direct.Shape("lojalua.com.br/busca?q=bota", "tênis azul") == null && Direct.Shape("lojalua.com.br/u/12345/s?q=bota", "bota") == null && Direct.Shape("lojalua.com.br/busca", "bota") == null);
                Sight a = Screen_.Of("chrome.exe", "Loja Lua", "campo:Buscar"), b = Screen_.Of("chrome.exe", "bota", "item:Bota azul"), other = Screen_.Of("chrome.exe", "Outra", "item:x"); a.Address = "lojalua.com.br"; b.Address = "lojalua.com.br/busca?q=bota"; other.Address = "outraloja.com.br"; Direct.Learn(other, b, "bota"); string none = Apps.Site("loja lua", "meia fina"); Direct.Learn(a, b, "bota"); Check("da próxima vez vai direto ao resultado", none == null && Apps.Site("loja lua", "meia fina") == "https://lojalua.com.br/busca?q=meia%20fina" && Apps.Site("loja lua", null) == null && Apps.Site("lojalua", "meia") == null && Apps.Site("google", "meia") == "https://www.google.com/search?q=meia");
            }
            finally { Direct.Forget(); }
        }
        /// A page with more than fits: what the request speaks of is not what is left out.
        static void Nearer_()
        {
            List<string> l = new List<string>(); for (int i = 0; i < 120; i++) l.Add("link:Seção número " + i); l.Add("texto:Vencimento do boleto"); l.Add("texto:18/03"); l.Add("botão:Fechar"); Sight s = Screen_.Of("chrome.exe", "Conta", l.ToArray()); string ask = "que dia vence o boleto", had = s.List(1000), now = Focus.List(s, ask, 1000);
            Check("o que o pedido fala aparece mesmo no fim da página", !had.Contains("Vencimento") && now.Contains("121 texto Vencimento do boleto") && now.Contains("122 texto 18/03") && now.Contains("123 botão Fechar") && now.Contains("há mais coisas") && now.Length < 1200); Check("desligado, ou cabendo tudo, é a mesma lista de sempre", With("foco", delegate { return Focus.List(s, ask, 1000); }) == had && Focus.List(s, ask, 90000) == s.List(90000));
            Sight few = Focus.Few(s, ask, 90); Check("lista com número fixo de coisas também", few.Spots.Count == 90 && few.Spots.Exists(delegate(Spot x) { return x.Name == "Vencimento do boleto" && x.Id == 121; }) && s.Spots.Count == 123 && object.ReferenceEquals(Focus.Few(s, ask, 500), s));
            Sight low = Screen_.Of("chrome.exe", "Conta", "botão:Fechar", "texto:Olá"); low.Rest.Add(new Spot { Kind = "link", Name = "Segunda via do boleto" }); low.Rest.Add(new Spot { Kind = "link", Name = "Trabalhe conosco" }); low.Rest.Add(new Spot { Kind = "botão", Name = "Boleto antigo", Off = true }); string far = Focus.List(low, ask, 4500);
            Check("o que está fora da vista e o pedido nomeia vem pelo nome", far.Contains("Fora da vista") && far.Contains("- link Segunda via do boleto") && !far.Contains("Trabalhe") && !far.Contains("antigo") && low.Find("Segunda via do boleto", "clicar") != null); low.Spots.Add(new Spot { Id = 3, Kind = "botão", Name = "Vence hoje: boleto" }); Check("e não vem quando algo à vista já diz mais", !Focus.List(low, ask, 4500).Contains("Fora da vista"));
        }
        /// The answer is down the page.
        static void Farther_()
        {
            Sight s = Screen_.Of("chrome.exe", "Trocas", "botão:Menu", "texto:Início"); s.Texts.Clear(); foreach (string x in new string[] { "Início", "Moda", "Casa", "Festa", "Bebês", "Praia", "Couro", "Ajuda", "Contato", "Sobre", "Mapa", "Vagas" }) s.Texts.Add(x); s.Texts.Add("As lojas físicas abrem de segunda a sábado, menos em feriados da cidade."); s.Texts.Add("O prazo para devolver o casaco é de 30 dias depois da entrega."); string ask = "qual o prazo pra devolver o casaco?", got = Focus.Reading(s, ask);
            Check("lê o trecho que está abaixo, sem o menu: " + got, got != null && got.StartsWith("Janela: chrome.exe - Trocas\n") && got.Contains("30 dias") && !got.Contains("Bebês")); Check("não relê o que já está à vista nem o que não fala do assunto", Focus.Reading(s, "quanto custa o frete para o interior?") == null && With("longe", delegate { return Focus.Reading(s, ask) ?? "não"; }) == "não"); s.Spots.Add(new Spot { Id = 9, Kind = "texto", Name = "O prazo para devolver o casaco é de 30 dias depois da entrega." }); Check("à vista, não precisa", Focus.Reading(s, ask) == null);
        }
        /// Thinking about a page that is still coming is time lost, and so is waiting for one that never ends.
        static void Waited_()
        {
            Func<string, bool> busy = delegate(string x) { return Ready.Busy(Screen_.Of("chrome.exe", "Horta", x), "vê a horta"); }; Check("sabe quando a tela ainda está chegando", busy("botão:Parar o carregamento desta página") && busy("texto:Carregando…") && busy("texto:Loading") && !busy("texto:Carregando 40%") && !busy("botão:Carregar mais") && !busy("texto:Aguarde o ônibus na plataforma de embarque") && !Ready.Busy(Screen_.Of("app.exe", "Horta", "texto:Carregando"), "espera sair o carregando"));
            Func<string> go = delegate { List<string> heard = new List<string>(); Slow_ h = new Slow_(); h.Left = 7; h.Now = Screen_.Of("app.exe", "Horta", "texto:Carregando", "texto:a", "texto:b", "texto:c"); h.Then = Screen_.Of("app.exe", "Horta", "botão:Regar canteiro", "texto:a", "texto:b", "texto:c"); Turns(h, "resolve isso na horta pra mim", new string[] { "desisto Parei." }, heard, null); return heard.Count > 0 && heard[0].Contains("Regar canteiro") ? "pronta" : "pela metade"; }; string on = go(), off = With("carga", go); Check("só pensa com a tela pronta: " + on + " / " + off, on == "pronta" && off == "pela metade");
            System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); Slow_ never = new Slow_(); never.Left = int.MaxValue; never.Now = Screen_.Of("app.exe", "Horta", "texto:Carregando", "texto:a", "texto:b", "texto:c"); List<string> asked = new List<string>(); Turns(never, "resolve isso na horta pra mim", new string[] { "desisto Parei." }, asked, null); Check("tela que nunca termina não prende (" + w.ElapsedMilliseconds + " ms)", asked.Count > 0 && w.ElapsedMilliseconds < 8000);
        }
    }
}
