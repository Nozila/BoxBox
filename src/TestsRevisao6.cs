using System;
using System.Collections.Generic;
using System.IO;

namespace BoxBox
{
    /// What the review of the method of the agent and of the voice found. Names, sites and screens are invented.
    static partial class Tests
    {
        /// The field where a page asks for an address is not the bar of the browser: what goes in it is where somebody lives.
        static void Street6_()
        {
            Sight w = Screen_.Of("chrome.exe", "Entrega", "campo:Digite o endereço de entrega", "campo:Enter your address or enter address manually", "campo:Digite o endereço ou CEP", "campo:Buscar rua ou digite o endereço", "campo:Pesquisar com o Google ou introduzir endereço", "campo:Search with Google or enter address", "campo:Barra de endereço e de pesquisa"); w.Address = "exemplo.com/entrega"; string bars = ""; foreach (Spot s in w.Spots) bars += Direct.IsBar(s, w) ? "1" : "0"; Check("campo de endereço de uma página não é a barra do navegador: " + bars, bars == "0000111");
            Check("e o endereço da pessoa não vira uma busca", Direct.Tab(new Step("escrever", w.Spots[0].Name, "Rua das Flores, 10"), w.Spots[0], w, null, "preenche a entrega") == null && Direct.Tab(new Step("escrever", w.Spots[6].Name, "exemplo.com/horta"), w.Spots[6], w, null, "digita o endereço exemplo.com/horta") == null);
        }
        /// The bar of the browser is a way to an address like any other, also when the request speaks of it and the text is really typed there.
        static void Typed6_()
        {
            Sight w = Screen_.Of("chrome.exe", "Horta", "campo:Barra de endereço e de pesquisa", "campo:Recado"); Func<string, int, string> judge = delegate(string text, int n) { string why; Spot at = n < 0 ? null : w.Spots[n]; return Guard.Judge(new Step("escrever", at == null ? "" : at.Name, text), at, w, "escreve isso na barra de endereço", "", new List<string> { "lojalua" }, out why).ToString(); };
            foreach (string s in new string[] { "javascript:alert(1)", " JavaScript: alert(1)", "data:text/html,oi", "file:///C:/Users", "nubank.com.br", "https://lojalua.com.br/a", "exemplo.com/jogo.exe", "nubank.com.br:443", "https:nubank.com.br", "https://www.nubank.com.br/ x", "https://nubank.com.br/" + new string('a', 400), "exemplo.com:8080/jogo.exe" }) Check("digitado na barra, vale a mesma trava de abrir: " + s, judge(s, 0) == "No"); foreach (string s in new string[] { "javascript:alert(1)", "data:text/html,oi", "file:///C:/Users" }) Check("e com o cursor já nela: " + s, judge(s, -1) == "No");
            Check("o que é busca, endereço comum ou texto de uma página segue", judge("bolo de milho", 0) == "Go" && judge("exemplo.com/horta", 0) == "Go" && judge("chrome://downloads", 0) == "Go" && judge("Data: 12/03", -1) == "Go" && judge("nubank.com.br", 1) == "Go" && judge("javascript: aula 2", 1) == "Go");
        }
        /// The words of a setting of Windows in a request that is about something else.
        static void Setting6_()
        {
            Func<List<string[]>> had = Apps.Source; Apps.Source = delegate { return new List<string[]> { new string[] { "Bloco de Notas", "notepad" } }; }; Apps.Forget(); try
            {
                Table("ajuste do Windows só quando é ele que vai mudar", new string[] { "liga a luz noturna|nightlight", "por favor, desliga o wifi|network-wifi", "você pode ligar o bluetooth|bluetooth", "quero trocar meu papel de parede para uma foto azul|personalization-background", "conecta o bluetooth no fone|bluetooth", "deixa a luz noturna do windows ligada|nightlight", "abre as fotos e ativa o modo avião|network-airplanemode", "muda a cor da barra de tarefas|taskbar", "ativa a área de transferência|clipboard", "turn on the night light|nightlight",
                    "responde para a Ana que o wifi está desligado|não", "manda para o Leo: liga o wifi|não", "escreve que o bluetooth não liga|não", "muda o papel de parede da conversa com a Ana|não", "ativa o não perturbe no grupo da família|não", "coloca o link na área de transferência|não", "coloca essa foto de papel de parede|não", "muda o nome da rede wifi|não", "cria um texto sobre papel de parede e coloca o título Lua|não" }, delegate(string s) { Step p = Direct.Panel(s, null); return p == null ? "não" : p.Target.Replace("ms-settings:", ""); });
            }
            finally { Apps.Source = had; Apps.Forget(); }
        }
        /// What is learned from an address stays on the disk: only where a site searches, and never what a person has there.
        static void Learned6_()
        {
            Func<string, string> shape = delegate(string a) { return Direct.Shape(a, "ana silva") ?? "não"; }; Check("a busca de um site é aprendida", shape("lojalua.com.br/busca?q=ana+silva") == "https://lojalua.com.br/busca?q={0}" && shape("lojalua.com.br/pt-br/catalogsearch/result/?q=ana+silva") == "https://lojalua.com.br/pt-br/catalogsearch/result/?q={0}" && shape("lojalua.com.br/?s=ana+silva") == "https://lojalua.com.br/?s={0}" && shape("lojalua.com.br/sch/i.html?_nkw=ana%20silva") == "https://lojalua.com.br/sch/i.html?_nkw={0}");
            Check("formulário que não é busca não vira endereço para abrir depois", shape("lojalua.com.br/cadastro?nome=ana+silva") == "não" && shape("lojalua.com.br/?nome=ana+silva") == "não" && shape("lojalua.com.br/sair?email=ana+silva") == "não"); Check("nem o caminho que leva o nome de alguém", shape("lojalua.com.br/leo-souza?q=ana+silva") == "não" && shape("lojalua.com.br/u/leosouza/busca?q=ana+silva") == "não");
            try
            {
                Sight a = Screen_.Of("chrome.exe", "Loja Lua", "campo:Buscar"), b = Screen_.Of("chrome.exe", "bota", "item:Bota"), closed = Screen_.Of("msedge.exe", "bota - [InPrivate] - Microsoft Edge", "item:Bota"), veiled = Screen_.Of("chrome.exe", "bota", "botão:Anônima", "item:Bota"); a.Address = "lojalua.com.br"; b.Address = closed.Address = veiled.Address = "lojalua.com.br/busca?q=bota"; Direct.Forget(); Direct.Learn(a, closed, "bota"); Direct.Learn(a, veiled, "bota"); string none = Apps.Site("loja lua", "meia"); Direct.Learn(a, b, "bota"); Check("janela anônima não deixa o site escrito no disco", none == null && Apps.Site("loja lua", "meia") != null);
            }
            finally { Direct.Forget(); }
        }
        /// A page that never finishes and whose title counts: another window at each look, for who goes by the title.
        sealed class Endless_ : IHands { public int Turn; public Sight Look() { return Screen_.Of("chrome.exe", "Horta " + Turn, "botão:Parar o carregamento desta página", "botão:Regar", "texto:a", "texto:b"); } public string Act(Step s, Spot at, Sight w) { Turn++; return null; } public byte[] Picture(Sight w) { return null; } public string Snap(Sight w, bool whole) { return null; } public string Stage() { return ""; } }
        static void Endless6_()
        {
            List<string> heard = new List<string>(); string[] says = new string[7]; for (int i = 0; i < 6; i++) says[i] = "rolar baixo " + (i + 1); says[6] = "desisto Parei."; Method.Forget(); Turns(new Endless_(), "resolve isso na horta pra mim", says, heard, null); string told = Method.Told(); Method.Forget(); Check("página que nunca acaba, com o título mudando, só é esperada três vezes na tarefa: " + told + ", " + heard.Count + " respostas", heard.Count > 4 && (told + ",").Contains("carga 3,"));
        }
    }
}
