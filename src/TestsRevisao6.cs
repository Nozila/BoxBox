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
            foreach (string s in new string[] { "javascript:alert(1)", " JavaScript: alert(1)", "data:text/html,oi", "file:///C:/Users", "nubank.com.br", "https://lojalua.com.br/a", "exemplo.com/jogo.exe" }) Check("digitado na barra, vale a mesma trava de abrir: " + s, judge(s, 0) == "No"); foreach (string s in new string[] { "javascript:alert(1)", "data:text/html,oi", "file:///C:/Users" }) Check("e com o cursor já nela: " + s, judge(s, -1) == "No");
            Check("o que é busca, endereço comum ou texto de uma página segue", judge("bolo de milho", 0) == "Go" && judge("exemplo.com/horta", 0) == "Go" && judge("chrome://downloads", 0) == "Go" && judge("Data: 12/03", -1) == "Go" && judge("nubank.com.br", 1) == "Go" && judge("javascript: aula 2", 1) == "Go");
        }
    }
}
