namespace BoxBox
{
    /// The words that change with the kind of computer: what a computer does not have is never named in it. Each one takes the computer it speaks of, so that all the kinds can be read in one test.
    static class Suited
    {
        /// The one the screens speak of. In a picture it is the one of the example, whatever machine draws it.
        internal static Chassis Here { get { return Ui.Staged ? Chassis.Sample(Ui.Grand) : Chassis.Now; } }
        /// It can be used away from the wall.
        static bool Free(Chassis c) { return c.HasCell || c.Portable; }

        internal static string Plan(Chassis c) { return Free(c) ? Lang.T("Não segura o processador na tomada.") : Lang.T("Não segura o processador."); }
        internal static string Saves(Chassis c) { return Free(c) ? Lang.T("Poupa a bateria") : Lang.T("Gasta menos energia"); }
        internal static string Black(Chassis c) { return Free(c) ? Lang.T("O Windows não registrou o motivo. Vale lembrar se foi tela preta, bateria ou o botão segurado.") : Lang.T("O Windows não registrou o motivo. Vale lembrar se foi tela preta, falta de luz ou o botão segurado."); }
        internal static string Dust(Chassis c) { return c.Tower ? Lang.T(" °C nas últimas 3 partidas. Pode ser o ambiente, o ar do gabinete ou poeira nas ventoinhas.") : Lang.T(" °C nas últimas 3 partidas. Pode ser o ambiente, a mesa ou poeira nas ventoinhas."); }
        internal static string Bios(Chassis c) { return Free(c) ? Lang.T("BIOS só vale trocar se a nova corrige algo que você sente, sempre na tomada.") : Lang.T("BIOS só vale trocar se a nova corrige algo que você sente, e sem risco de faltar luz no meio."); }
        internal static string Trial(Chassis c) { return Free(c) ? Lang.T("Leva uns 6 minutos, na tomada e sem jogo. Confere a placa no original, procura, confirma o valor e mede se valeu.") : Lang.T("Leva uns 6 minutos, sem jogo. Confere a placa no original, procura, confirma o valor e mede se valeu."); }
        internal static string Power(Chassis c) { return Free(c) ? Lang.T("Ligue o carregador para fazer o teste.") : Lang.T("Faltou luz. Faça o teste quando ela voltar."); }
        internal static string Rest(Chassis c) { return Free(c) ? Lang.T("Descansando enquanto ele está na bateria.") : Lang.T("Descansando enquanto ele está no no-break."); }
        internal static string RestShort(Chassis c) { return Free(c) ? Lang.T("na bateria") : Lang.T("no no-break"); }
        internal static string TwoCards(Chassis c) { return Free(c) ? Lang.T("O Windows não deixa copiar esta tela por esta placa. Em notebooks com duas placas, escolha a placa econômica para o Box Box em Configurações do Windows, Tela, Elementos gráficos.") : Lang.T("O Windows não deixa copiar esta tela por esta placa. Com duas placas de vídeo, escolha para o Box Box, em Configurações do Windows, Tela, Elementos gráficos, a placa em que o monitor está ligado."); }
        /// What may still be behind the falls of the card, when no driver explains them: only a case has cables from the power supply to the card.
        internal static string Left(Chassis c) { return Free(c) ? Lang.T(". O que ainda pode ser: o driver da placa integrada, a BIOS, a energia ou a própria placa. Se já atualizou os dois primeiros, é hora da assistência.") : c.Kind == "mini" || c.Kind == "aio" ? Lang.T(". O que ainda pode ser: o driver da placa integrada, a BIOS, a fonte de energia ou a própria placa. Se já conferiu os três primeiros, é hora da assistência.") : Lang.T(". O que ainda pode ser: a BIOS, a fonte de energia, os cabos dela na placa ou a própria placa. Se já conferiu os três primeiros, é hora da assistência."); }
        /// Who has the fans, the battery and the lights of a computer that the program was not tested on.
        internal static string Others(Chassis c)
        {
            switch (c.Kind) { case "desktop": return Lang.T("As ventoinhas do gabinete ficam com a placa-mãe"); case "notebook": return Lang.T("Ventoinhas, bateria e luz do teclado ficam com o programa do fabricante"); case "handheld": return Lang.T("Ventoinha, bateria e luzes ficam com o programa do fabricante"); case "tablet": return Lang.T("Ventoinha e bateria ficam com o programa do fabricante"); case "vm": return Lang.T("As ventoinhas ficam com o computador que hospeda este"); default: return c.HasCell ? Lang.T("Ventoinha e bateria ficam com o programa do fabricante") : Lang.T("As ventoinhas ficam com o programa do fabricante"); }
        }
        internal static string Untested(Chassis c) { return c.Kind == "notebook" ? Lang.T("). Por segurança, cores do teclado, ventoinhas, modo de energia, bateria e termostato ficam desligados.") : Free(c) ? Lang.T("). Por segurança, luzes, ventoinhas, modo de energia, bateria e termostato ficam desligados.") : Lang.T("). Por segurança, luzes, ventoinhas, modo de energia e termostato ficam desligados."); }
        /// What a profile really keeps in this computer.
        internal static string Kept(bool plain) { return plain ? Lang.T("Placa de vídeo, overlay e o resto dos ajustes, tudo junto.") : Lang.T("Energia, ventoinhas, placa de vídeo, overlay e luz do teclado, tudo junto."); }
        internal static string Opening(string kind) { return kind == "notebook" ? Lang.T("Abrir o notebook pode afetar a garantia.") : kind == "handheld" || kind == "tablet" ? Lang.T("Abrir o aparelho pode afetar a garantia.") : kind == "mini" || kind == "aio" ? Lang.T("Abrir o computador pode afetar a garantia. Tire ele da tomada antes.") : Lang.T("Baixo, com o computador fora da tomada."); }
        internal static string Parts(string kind)
        {
            switch (kind) { case "notebook": return Lang.T("Memória RAM e SSD, na maioria dos notebooks. Placa e processador costumam ser soldados."); case "handheld": case "tablet": return Lang.T("O SSD, em muitos modelos. Memória, placa e processador costumam ser soldados."); case "mini": case "aio": return Lang.T("Memória RAM e SSD, na maioria dos modelos. Placa e processador costumam ser soldados."); case "vm": return Lang.T("Nenhuma daqui. Memória e núcleos se mudam no computador que hospeda este."); case "desktop": return Lang.T("Todas. A que mais segura os seus jogos aparece nos conselhos, quando houver partidas medidas."); default: return Lang.T("Depende do modelo. Memória RAM e SSD são as mais comuns."); }
        }
        internal static string Locked(bool goes) { return goes ? Lang.T("No ThrottleStop, em FIVR, olhe se aparece Locked. Em muitos notebooks a BIOS bloqueia, e aí não há caminho por programa. Se estiver livre, comece em −30 mV e desça de 10 em 10.") : Lang.T("No ThrottleStop, em FIVR, olhe se aparece Locked. Se aparecer, o caminho é a BIOS da placa-mãe. Se estiver livre, comece em −30 mV e desça de 10 em 10."); }
        /// The four words of the rest of the cover: the least charge, on it, on the wall, and when. A computer with nothing but the wall only has the third.
        internal static string[] Sleep(bool cell, Chassis c) { return new string[] { c.Backup ? Lang.T("Carga mínima") : Lang.T("Bateria mínima"), c.Backup ? Lang.T("Hibernar no no-break") : Lang.T("Hibernar na bateria"), cell ? Lang.T("Hibernar na tomada") : Lang.T("Hibernar sozinha"), !cell ? Lang.T("Hiberna só quando nada está em andamento.") : c.Backup ? Lang.T("Hiberna só quando nada está em andamento, ou ao chegar na carga mínima.") : Lang.T("Hiberna só quando nada está em andamento, ou ao chegar na bateria mínima.") }; }
        /// What to try when the falls come with the change of the energy: a charger there, a no-break here.
        internal static string[] Plug(bool goes, bool moved)
        {
            if (moved) return goes ? new string[] { Lang.T("Não mexer no carregador com ele ligado"), Lang.T("Ligue ou tire o carregador só com o computador desligado."), Lang.T("Se as quedas vêm da troca entre tomada e bateria.") } : new string[] { Lang.T("Tirar o no-break do caminho"), Lang.T("Por uns dias, ligue o computador direto na parede, sem o no-break."), Lang.T("Se as quedas vêm da troca entre a tomada e o no-break.") };
            return goes ? new string[] { Lang.T("Usar só na tomada"), Lang.T("Por uns dias, não use o computador na bateria."), Lang.T("Se as quedas vêm da bateria.") } : new string[] { Lang.T("Desligar quando faltar luz"), Lang.T("Por uns dias, desligue o computador assim que ele passar para o no-break."), Lang.T("Se as quedas vêm do no-break.") };
        }
        /// One name for what was on when it fell: 0 without the wall, 1 with it, 2 just after the change.
        internal static string Fed(bool goes, int what) { return what == 1 ? Lang.T("Estar na tomada") : what == 0 ? goes ? Lang.T("Estar na bateria") : Lang.T("Estar no no-break") : goes ? Lang.T("Os 5 minutos depois de ligar ou tirar o carregador") : Lang.T("Os 5 minutos depois de a luz cair ou voltar"); }
    }
}
