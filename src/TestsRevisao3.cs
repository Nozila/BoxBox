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
        /// It opens again by itself only when that takes nothing away from the person.
        static void Calmly_()
        {
            Check("driver trocado: reabre só com tudo parado", CardLib.Free(false, false, false, false, 61) && !CardLib.Free(true, false, false, false, 61) && !CardLib.Free(false, true, false, false, 61) && !CardLib.Free(false, false, true, false, 61) && !CardLib.Free(false, false, false, true, 61) && !CardLib.Free(false, false, false, false, 5));
            bool before = Chore.Busy; Chore.Take("meta revisao"); bool goal = Chore.Busy; Chore.Take("revisao"); bool task = Chore.Busy; Chore.Free("revisao"); Chore.Free("meta revisao"); Check("tarefa no meio segura a reabertura, e meta que continua depois não segura", !before && !goal && task && !Chore.Busy);
        }
        // ---- fim
    }
}
