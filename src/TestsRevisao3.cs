using System;
using System.Collections.Generic;

namespace BoxBox
{
    static partial class Tests
    {
        /// The driver of the card changed: the other library of NVIDIA, the one of the profiles and of the curve, is not asked anything either.
        static void OldLib_()
        {
            Func<string> ask = CardLib.Ask; try
            {
                CardLib.Forget(); CardLib.Ask = delegate { return "2"; }; CardLib.Seen("1"); CardLib.Seen("2"); int code; List<VoltPoint> curve = new VoltCurve().Read(out code);
                Check("driver trocado: os perfis dos jogos não chamam mais a biblioteca velha", DriverProfile.WriteAll("lua.exe", new Dictionary<uint, uint?> { { DriverProfile.Limit, 60 } }, false) == CardLib.Old && DriverProfile.Read("lua.exe") == null && DriverProfile.Allowed(DriverProfile.Sync) == null);
                Check("nem a curva, nem o nome do jogo", curve == null && code == CardLib.Old && NvCatalog.Name(@"X:\jogos\lua torta revisao.exe") == null); Check("e a pessoa lê o motivo", VoltCurve.Why(code).Contains("trocado"));
            }
            finally { CardLib.Ask = ask; CardLib.Forget(); }
        }
        // ---- fim
    }
}
