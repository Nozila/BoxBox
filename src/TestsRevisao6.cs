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
    }
}
