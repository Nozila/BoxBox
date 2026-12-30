using System;

namespace BoxBox
{
    static partial class Tests
    {
        /// The driver of the card changed with the program open: nothing is asked of the old library any more, and the program opens again only when the new driver has settled.
        static void Chip_()
        {
            Func<string> ask = CardLib.Ask; try
            {
                CardLib.Forget(); Check("o driver do começo pode ser perguntado", CardLib.Seen("32.0.16.1000") && CardLib.Seen("32.0.16.1000") && !CardLib.Gone);
                Check("driver trocado com o programa aberto: a biblioteca velha não é mais usada", !CardLib.Seen("32.0.16.2000") && CardLib.Gone && !CardLib.Same()); Check("e voltar à versão antiga não a acorda", !CardLib.Same());
                DateTime t = new DateTime(2026, 5, 4, 14, 0, 0, DateTimeKind.Utc); Check("só reabre com o driver novo parado há um minuto", !CardLib.Ready("32.0.16.2000", t) && !CardLib.Ready("32.0.16.2000", t.AddSeconds(30)) && CardLib.Ready("32.0.16.2000", t.AddSeconds(70)));
                Check("troca ainda andando recomeça a conta", !CardLib.Ready(null, t.AddSeconds(80)) && !CardLib.Ready("32.0.16.3000", t.AddSeconds(90)) && !CardLib.Ready("32.0.16.3000", t.AddSeconds(120)) && CardLib.Ready("32.0.16.3000", t.AddSeconds(160)));
                CardLib.Forget(); CardLib.Seen("32.0.16.1000"); Check("no meio da troca o driver some do registro, e isso também conta", !CardLib.Seen(null) && CardLib.Gone);
                CardLib.Forget(); Check("sem placa NVIDIA nada disso acontece", CardLib.Seen(null) && CardLib.Seen(null) && CardLib.Seen("") && !CardLib.Gone);
                CardLib.Forget(); int asked = 0; CardLib.Ask = delegate { asked++; return "1"; }; for (int i = 0; i < 50; i++) CardLib.Same(); Check("a versão não é lida a cada pergunta", asked == 1);
                CardLib.Fell(); Nvidia n = new Nvidia(); Stats s = new Stats(); n.Read(s); Check("depois da queda a leitura passa para o Windows", n.Missing && n.Tune(0, 0) != 0); n.Close();
            }
            finally { CardLib.Ask = ask; CardLib.Forget(); }
        }
    }
}
